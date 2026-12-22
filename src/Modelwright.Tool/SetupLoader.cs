using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;

namespace Modelwright.Tool;

/// <summary>Loads the user's assembly with its own dependencies and finds its setups.</summary>
internal static class SetupLoader
{
    /// <summary>The core assembly, shared between the tool and the user's code.</summary>
    private static readonly AssemblyName Core = typeof(IModelwrightSetup).Assembly.GetName();

    /// <summary>Loads <paramref name="assemblyPath"/> into its own load context.</summary>
    public static Assembly Load(string assemblyPath)
    {
        var path = Path.GetFullPath(assemblyPath);
        if (!File.Exists(path)) throw new ToolException($"Assembly '{assemblyPath}' does not exist.");

        try
        {
            return new ProjectLoadContext(path).LoadFromAssemblyPath(path);
        }
        catch (Exception e) when (e is BadImageFormatException or FileLoadException)
        {
            throw new ToolException($"Cannot load '{path}': {e.Message}");
        }
    }

    /// <summary>Checks that this runtime (<paramref name="runtimeMajor"/>) can run <paramref name="assembly"/>.</summary>
    public static void CheckRuntime(Assembly assembly, int runtimeMajor)
    {
        var runtime = assembly.GetReferencedAssemblies().FirstOrDefault(a => a.Name == "System.Runtime")?.Version;
        if (runtime is not null && runtime.Major > runtimeMajor)
            throw new ToolException(
                $"{assembly.GetName().Name} targets .NET {runtime.Major}, but the tool runs on .NET {runtimeMajor}. " +
                "Install a newer runtime or build the project for an older target framework.");
    }

    /// <summary>
    /// Checks that <paramref name="assembly"/> was built against a Modelwright version this tool can run:
    /// the same major version, and not newer than the tool's.
    /// </summary>
    public static void CheckVersion(Assembly assembly, Version toolVersion)
    {
        var reference = assembly.GetReferencedAssemblies().FirstOrDefault(a => a.Name == Core.Name)
            ?? throw new ToolException($"{assembly.GetName().Name} does not reference {Core.Name}.");

        CheckVersion(reference.Version ?? new Version(0, 0), toolVersion);
    }

    /// <summary>Checks a referenced Modelwright version against the tool's.</summary>
    public static void CheckVersion(Version referenced, Version toolVersion)
    {
        if (referenced.Major != toolVersion.Major || referenced > toolVersion)
            throw new ToolException(
                $"The project uses Modelwright {Format(referenced)}, the tool is {Format(toolVersion)}. " +
                "Install the tool version that matches the Modelwright package (dotnet tool update Modelwright.Tool --version ...).");
    }

    /// <summary>
    /// The setup types of <paramref name="assembly"/>: public, non-abstract classes implementing
    /// <see cref="IModelwrightSetup"/> with a public parameterless constructor, ordered by full name, and
    /// limited to <paramref name="names"/> (simple or full names) when any are given.
    /// </summary>
    public static IReadOnlyList<Type> FindSetups(Assembly assembly, IReadOnlyCollection<string> names)
    {
        Type[] types;
        try
        {
            types = assembly.GetExportedTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            types = e.Types.Where(t => t is not null).ToArray()!;
        }
        catch (Exception e) when (e is FileNotFoundException or FileLoadException)
        {
            throw new ToolException($"Cannot load the types of {assembly.GetName().Name}: {e.Message}");
        }

        var setups = types
            .Where(t => t.IsClass && !t.IsAbstract && typeof(IModelwrightSetup).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) is not null)
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .ToList();

        if (setups.Count == 0)
            throw new ToolException($"{assembly.GetName().Name} has no public class implementing {nameof(IModelwrightSetup)} with a public parameterless constructor.");
        if (names.Count == 0) return setups;

        var unknown = names.Where(n => !setups.Any(t => Matches(t, n))).ToList();
        if (unknown.Count > 0)
            throw new ToolException(
                $"No setup named {string.Join(", ", unknown.Select(n => $"'{n}'"))}. Setups: {string.Join(", ", setups.Select(t => t.FullName))}.");

        return setups.Where(t => names.Any(n => Matches(t, n))).ToList();
    }

    private static bool Matches(Type type, string name) =>
        string.Equals(type.Name, name, StringComparison.Ordinal) || string.Equals(type.FullName, name, StringComparison.Ordinal);

    private static string Format(Version version) => version.ToString(3);

    /// <summary>
    /// Resolves the user's dependencies from its <c>.deps.json</c> and output directory, but shares the core
    /// assembly with the tool so that <see cref="IModelwrightSetup"/> is the same type on both sides.
    /// </summary>
    private sealed class ProjectLoadContext(string assemblyPath) : AssemblyLoadContext($"Modelwright: {Path.GetFileName(assemblyPath)}")
    {
        private readonly AssemblyDependencyResolver _resolver = new(assemblyPath);
        private readonly string _directory = Path.GetDirectoryName(assemblyPath)!;

        protected override Assembly? Load(AssemblyName name)
        {
            if (string.Equals(name.Name, Core.Name, StringComparison.Ordinal)) return null;

            var path = _resolver.ResolveAssemblyToPath(name);
            if (path is null)
            {
                var local = Path.Combine(_directory, name.Name + ".dll");
                if (File.Exists(local)) path = local;
            }

            return path is null ? null : LoadFromAssemblyPath(path);
        }

        protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
        {
            var path = _resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
            return path is null ? IntPtr.Zero : LoadUnmanagedDllFromPath(path);
        }
    }
}
