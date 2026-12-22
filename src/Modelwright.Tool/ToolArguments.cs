using System;
using System.Collections.Generic;

namespace Modelwright.Tool;

/// <summary>What the command line asks for.</summary>
internal enum ToolCommand
{
    Run,
    Help,
    Version
}

/// <summary>Parsed command line of <c>dotnet modelwright</c>.</summary>
internal sealed record ToolArguments
{
    public ToolCommand Command { get; init; } = ToolCommand.Run;

    public RunMode Mode { get; init; }

    /// <summary>Project file or directory; null for the current directory.</summary>
    public string? Project { get; init; }

    /// <summary>Built assembly to load instead of building a project.</summary>
    public string? Assembly { get; init; }

    /// <summary>Root directory passed to the setups; null for the current directory.</summary>
    public string? Root { get; init; }

    public string Configuration { get; init; } = "Debug";

    public string? Framework { get; init; }

    public bool NoBuild { get; init; }

    /// <summary>Setup class names (simple or full) to run; empty for all.</summary>
    public IReadOnlyList<string> Setups { get; init; } = [];

    public const string Usage =
        """
        Usage: dotnet modelwright <write|verify> [options]

        Builds the project, finds its IModelwrightSetup classes and runs them.

        Options:
          -p, --project <path>        Project file or directory (default: the current directory).
          -a, --assembly <path>       Load this built assembly instead of building a project.
          -r, --root <dir>            Root directory passed to the setups (default: the current directory).
          -c, --configuration <name>  Build configuration (default: Debug).
          -f, --framework <tfm>       Target framework of a multi-targeted project
                                      (default: the newest one this runtime can load).
              --no-build              Do not build the project; use its existing output.
          -s, --setup <name>          Run only this setup class (simple or full name); repeatable.
          -h, --help                  Show this help.
              --version               Show the tool version.

        Exit codes: 0 succeeded, 1 errors or out-of-date files, 2 the tool could not run.
        """;

    /// <summary>Parses <paramref name="args"/>; returns null and sets <paramref name="error"/> when they are invalid.</summary>
    public static ToolArguments? Parse(IReadOnlyList<string> args, out string? error)
    {
        error = null;
        if (args.Count == 0)
        {
            error = "Specify a command: write or verify.";
            return null;
        }

        var result = new ToolArguments();
        List<string> setups = [];
        RunMode? mode = null;

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "-h" or "--help" or "-?":
                    return new ToolArguments { Command = ToolCommand.Help };
                case "--version":
                    return new ToolArguments { Command = ToolCommand.Version };
                case "write" or "verify" when mode is null:
                    mode = arg == "write" ? RunMode.Write : RunMode.Verify;
                    break;
                case "--no-build":
                    result = result with { NoBuild = true };
                    break;
                case "-p" or "--project":
                    result = result with { Project = Value(args, ref i, ref error) };
                    break;
                case "-a" or "--assembly":
                    result = result with { Assembly = Value(args, ref i, ref error) };
                    break;
                case "-r" or "--root":
                    result = result with { Root = Value(args, ref i, ref error) };
                    break;
                case "-c" or "--configuration":
                    result = result with { Configuration = Value(args, ref i, ref error) ?? "" };
                    break;
                case "-f" or "--framework":
                    result = result with { Framework = Value(args, ref i, ref error) };
                    break;
                case "-s" or "--setup":
                    if (Value(args, ref i, ref error) is { } setup) setups.Add(setup);
                    break;
                default:
                    error = arg.StartsWith("-", StringComparison.Ordinal)
                        ? $"Unknown option '{arg}'."
                        : $"Unexpected argument '{arg}'.";
                    break;
            }

            if (error is not null) return null;
        }

        if (mode is null)
        {
            error = "Specify a command: write or verify.";
            return null;
        }

        if (result.Assembly is not null && (result.Project is not null || result.Framework is not null || result.NoBuild))
        {
            error = "--assembly cannot be combined with --project, --framework or --no-build.";
            return null;
        }

        return result with { Mode = mode.Value, Setups = setups };
    }

    private static string? Value(IReadOnlyList<string> args, ref int index, ref string? error)
    {
        if (index + 1 < args.Count && !args[index + 1].StartsWith("-", StringComparison.Ordinal))
            return args[++index];

        error = $"Option '{args[index]}' needs a value.";
        return null;
    }
}
