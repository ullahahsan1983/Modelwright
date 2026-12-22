using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Modelwright.Tool;

/// <summary>Raised when the tool cannot go on; the message is shown to the user.</summary>
internal sealed class ToolException(string message) : Exception(message);

/// <summary>Finds, builds and locates the output of the project holding the setups.</summary>
internal sealed class ProjectBuilder(IProcessRunner processes, string dotnet)
{
    private static readonly Regex NetVersion = new(@"^net(\d+)\.\d+(-.+)?$", RegexOptions.CultureInvariant);

    /// <summary>The <c>dotnet</c> host to run SDK commands with.</summary>
    public static string FindDotnet()
    {
        var host = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        if (!string.IsNullOrEmpty(host) && File.Exists(host)) return host;

        var process = Environment.ProcessPath;
        return process is not null && Path.GetFileNameWithoutExtension(process).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? process
            : "dotnet";
    }

    /// <summary>The project file for <paramref name="path"/> (a file, a directory with one project, or null for <paramref name="currentDirectory"/>).</summary>
    public static string FindProject(string? path, string currentDirectory)
    {
        var full = Path.GetFullPath(path ?? ".", currentDirectory);
        if (File.Exists(full)) return full;
        if (!Directory.Exists(full)) throw new ToolException($"Project '{path}' does not exist.");

        var projects = Directory.GetFiles(full, "*.*proj")
            .Where(f => f.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
                        || f.EndsWith(".fsproj", StringComparison.OrdinalIgnoreCase)
                        || f.EndsWith(".vbproj", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();

        return projects.Count switch
        {
            1 => projects[0],
            0 => throw new ToolException($"No project file in '{full}'. Pass --project."),
            _ => throw new ToolException($"More than one project file in '{full}'. Pass --project.")
        };
    }

    /// <summary>
    /// Picks the target framework of a multi-targeted project: the newest <c>netN.M</c> whose major version
    /// this runtime (<paramref name="runtimeMajor"/>) can load.
    /// </summary>
    public static string? PickFramework(string targetFrameworks, int runtimeMajor) =>
        targetFrameworks.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(tfm => (Tfm: tfm, Major: MajorVersion(tfm)))
            .Where(x => x.Major is >= 5 && x.Major <= runtimeMajor)
            .OrderByDescending(x => x.Major)
            .Select(x => x.Tfm)
            .FirstOrDefault();

    /// <summary>Major .NET version of a <c>netN.M</c> target framework, or null for other frameworks.</summary>
    public static int? MajorVersion(string targetFramework)
    {
        var match = NetVersion.Match(targetFramework);
        return match.Success ? int.Parse(match.Groups[1].Value) : null;
    }

    /// <summary>Builds the project (unless <paramref name="noBuild"/>) and returns the path of its output assembly.</summary>
    public string BuildAndLocate(string project, string configuration, string? framework, bool noBuild, int runtimeMajor)
    {
        var directory = Path.GetDirectoryName(project)!;
        var properties = Query(project, directory, configuration, framework);

        if (framework is null && string.IsNullOrEmpty(properties.TargetFramework))
        {
            framework = PickFramework(properties.TargetFrameworks, runtimeMajor)
                ?? throw new ToolException(
                    $"None of the target frameworks '{properties.TargetFrameworks}' can be loaded by .NET {runtimeMajor}. Pass --framework.");
            properties = Query(project, directory, configuration, framework);
        }

        var targetFramework = framework ?? properties.TargetFramework;
        if (MajorVersion(targetFramework) is { } major && major > runtimeMajor)
            throw new ToolException($"The project targets {targetFramework}, but the tool runs on .NET {runtimeMajor}. Install a newer runtime or pass --framework.");

        if (!noBuild)
        {
            // Copy package dependencies to the output so that a class library can be loaded from it.
            List<string> arguments = ["build", project, "-c", configuration, "-nologo", "-v", "q", "-p:CopyLocalLockFileAssemblies=true"];
            if (framework is not null) arguments.AddRange(["-f", framework]);

            var build = processes.Run(dotnet, arguments, directory);
            if (build.ExitCode != 0)
                throw new ToolException($"Build failed:{Environment.NewLine}{(build.Output + build.Error).Trim()}");
        }

        if (string.IsNullOrEmpty(properties.TargetPath))
            throw new ToolException($"Cannot determine the output assembly of '{project}'.");
        if (!File.Exists(properties.TargetPath))
            throw new ToolException($"'{properties.TargetPath}' does not exist. Build the project or leave out --no-build.");
        return properties.TargetPath;
    }

    private ProjectProperties Query(string project, string directory, string configuration, string? framework)
    {
        List<string> arguments =
        [
            "msbuild", project, "-nologo",
            "-getProperty:TargetPath", "-getProperty:TargetFramework", "-getProperty:TargetFrameworks",
            $"-p:Configuration={configuration}"
        ];
        if (framework is not null) arguments.Add($"-p:TargetFramework={framework}");

        var result = processes.Run(dotnet, arguments, directory);
        if (result.ExitCode != 0)
            throw new ToolException($"Cannot read the project '{project}':{Environment.NewLine}{(result.Output + result.Error).Trim()}");

        return ProjectProperties.Parse(result.Output);
    }
}

/// <summary>Properties read with <c>dotnet msbuild -getProperty</c>.</summary>
internal sealed record ProjectProperties(string TargetPath, string TargetFramework, string TargetFrameworks)
{
    public static ProjectProperties Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var properties = document.RootElement.GetProperty("Properties");
            return new ProjectProperties(Read(properties, "TargetPath"), Read(properties, "TargetFramework"), Read(properties, "TargetFrameworks"));
        }
        catch (JsonException e)
        {
            throw new ToolException($"Unexpected output from 'dotnet msbuild -getProperty' (needs the .NET 8 SDK or later): {e.Message}");
        }
    }

    private static string Read(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var value) ? value.GetString() ?? "" : "";
}
