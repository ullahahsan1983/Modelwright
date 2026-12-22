using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace Modelwright.Tool;

/// <summary>The <c>dotnet modelwright</c> command.</summary>
internal sealed class ModelwrightTool(TextWriter output, TextWriter error, IProcessRunner processes, string currentDirectory)
{
    public const int Succeeded = 0;
    public const int Failed = 1;
    public const int ToolError = 2;

    /// <summary>Version of the core assembly the tool runs with.</summary>
    public static Version CoreVersion { get; } = typeof(IModelwrightSetup).Assembly.GetName().Version!;

    public int Run(IReadOnlyList<string> args)
    {
        var arguments = ToolArguments.Parse(args, out var parseError);
        if (arguments is null)
        {
            error.WriteLine(parseError);
            error.WriteLine("Run 'dotnet modelwright --help' for usage.");
            return ToolError;
        }

        switch (arguments.Command)
        {
            case ToolCommand.Help:
                output.WriteLine(ToolArguments.Usage);
                return Succeeded;
            case ToolCommand.Version:
                output.WriteLine(ToolVersion());
                return Succeeded;
        }

        try
        {
            return Run(arguments);
        }
        catch (ToolException e)
        {
            error.WriteLine(e.Message);
            return ToolError;
        }
    }

    private int Run(ToolArguments arguments)
    {
        var assemblyPath = arguments.Assembly is not null
            ? Path.GetFullPath(arguments.Assembly, currentDirectory)
            : Build(arguments);

        var assembly = SetupLoader.Load(assemblyPath);
        SetupLoader.CheckRuntime(assembly, Environment.Version.Major);
        SetupLoader.CheckVersion(assembly, CoreVersion);
        var setups = SetupLoader.FindSetups(assembly, arguments.Setups);

        var root = Path.GetFullPath(arguments.Root ?? ".", currentDirectory);
        if (!Directory.Exists(root)) throw new ToolException($"Root directory '{root}' does not exist.");

        var exitCode = Succeeded;
        foreach (var type in setups)
        {
            output.WriteLine($"{type.FullName}:");
            RunResult result;
            try
            {
                var setup = (IModelwrightSetup)Activator.CreateInstance(type)!;
                result = setup.CreateRunner(root).Run(arguments.Mode);
            }
            catch (Exception e)
            {
                var inner = e is TargetInvocationException { InnerException: { } ie } ? ie : e;
                throw new ToolException($"{type.FullName} threw: {inner}");
            }

            output.Write(result.ToString());
            if (!result.Succeeded) exitCode = Failed;
        }

        return exitCode;
    }

    private string Build(ToolArguments arguments)
    {
        var project = ProjectBuilder.FindProject(arguments.Project, currentDirectory);
        if (!arguments.NoBuild) output.WriteLine($"Building {project}...");

        return new ProjectBuilder(processes, ProjectBuilder.FindDotnet())
            .BuildAndLocate(project, arguments.Configuration, arguments.Framework, arguments.NoBuild, Environment.Version.Major);
    }

    private static string ToolVersion() =>
        typeof(ModelwrightTool).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? CoreVersion.ToString(3);
}
