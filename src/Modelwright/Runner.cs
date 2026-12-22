using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Modelwright.Compatibility;
using Modelwright.Diagnostics;
using Modelwright.Emit;
using Modelwright.IO;
using Modelwright.Metadata;
using Modelwright.Resolution;

namespace Modelwright;

/// <summary>What a run does with generated output.</summary>
public enum RunMode
{
    /// <summary>Write changed files and delete stale generated files.</summary>
    Write,
    /// <summary>Change nothing; fail when any file differs from what would be generated.</summary>
    Verify,
}

/// <summary>Outcome for one file.</summary>
public enum FileStatus
{
    /// <summary>Content is up to date.</summary>
    Unchanged,
    /// <summary>Write mode: file was created.</summary>
    Created,
    /// <summary>Write mode: file was updated.</summary>
    Updated,
    /// <summary>Write mode: stale generated file was deleted.</summary>
    Deleted,
    /// <summary>Verify mode: file would be created.</summary>
    Missing,
    /// <summary>Verify mode: file content differs.</summary>
    Outdated,
    /// <summary>Verify mode: a generated file is no longer produced by its profile.</summary>
    Stale,
}

/// <summary>Outcome for one file.</summary>
/// <param name="Path">Path relative to the runner's root directory, with forward slashes.</param>
/// <param name="Status">Status.</param>
/// <param name="Detail">Extra information (e.g. the first differing line).</param>
public sealed record FileResult(string Path, FileStatus Status, string? Detail = null)
{
    /// <summary>True for statuses that fail a verify run.</summary>
    public bool IsVerifyFailure => Status is FileStatus.Missing or FileStatus.Outdated or FileStatus.Stale;

    /// <inheritdoc />
    public override string ToString() => $"{Status.ToString().ToLowerInvariant(),-9} {Path}" + (Detail is null ? "" : $" ({Detail})");
}

/// <summary>Result of <see cref="ModelwrightRunner.Run"/>.</summary>
public sealed class RunResult
{
    internal RunResult(RunMode mode, IReadOnlyList<Diagnostic> diagnostics, IReadOnlyList<FileResult> files)
    {
        Mode = mode;
        Diagnostics = diagnostics;
        Files = files;
    }

    /// <summary>Mode of the run.</summary>
    public RunMode Mode { get; }

    /// <summary>All diagnostics.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    /// <summary>All file outcomes.</summary>
    public IReadOnlyList<FileResult> Files { get; }

    /// <summary>Error diagnostics.</summary>
    public IEnumerable<Diagnostic> Errors => Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error);

    /// <summary>True when there are no errors and, in verify mode, every file is up to date.</summary>
    public bool Succeeded => !Errors.Any() && !Files.Any(f => f.IsVerifyFailure);

    /// <summary>Throws <see cref="ModelwrightException"/> with a readable report when the run did not succeed.</summary>
    public void ThrowIfFailed()
    {
        if (!Succeeded) throw new ModelwrightException(ToString());
    }

    /// <summary>A readable report of diagnostics (warnings and errors) and changed files.</summary>
    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.Append("Modelwright ").Append(Mode.ToString().ToLowerInvariant()).Append(": ")
          .Append(Succeeded ? "succeeded" : "FAILED").AppendLine();

        foreach (var d in Diagnostics.Where(d => d.Severity != DiagnosticSeverity.Info))
            sb.Append("  ").Append(d).AppendLine();
        foreach (var f in Files.Where(f => f.Status != FileStatus.Unchanged))
            sb.Append("  ").Append(f).AppendLine();

        if (Mode == RunMode.Verify && Files.Any(f => f.IsVerifyFailure))
            sb.AppendLine("  Generated contracts are out of date: run Modelwright in write mode and commit the result.");
        return sb.ToString();
    }
}

/// <summary>Raised by <see cref="RunResult.ThrowIfFailed"/>.</summary>
public sealed class ModelwrightException : Exception
{
    /// <summary>Creates the exception.</summary>
    public ModelwrightException(string message) : base(message) { }
}

/// <summary>Configures the emitters of one profile.</summary>
public sealed class JobBuilder
{
    internal List<(IEmitter Emitter, string OutputDirectory)> Emitters { get; } = [];

    internal string? SnapshotDirectory { get; private set; }

    /// <summary>Emits the profile with <paramref name="emitter"/> into <paramref name="outputDirectory"/> (relative to the runner root, or absolute).</summary>
    public JobBuilder Emit(IEmitter emitter, string outputDirectory)
    {
        Emitters.Add((emitter, outputDirectory));
        return this;
    }

    /// <summary>
    /// Keeps the contract snapshot <c>&lt;Profile&gt;.contract.json</c> in <paramref name="outputDirectory"/>
    /// (relative to the runner root, or absolute). Each run compares the profile with the committed snapshot
    /// and applies the profile's compatibility policy before anything is written.
    /// </summary>
    public JobBuilder Snapshot(string outputDirectory)
    {
        SnapshotDirectory = outputDirectory;
        return this;
    }
}

/// <summary>
/// Orchestrates profiles: build definitions → resolve and validate → emit → write or verify.
/// Host-agnostic: call it from a console app, a test, or a build task.
/// </summary>
public sealed class ModelwrightRunner
{
    private readonly string _root;
    private readonly IFileSystem _fileSystem;
    private readonly List<(ModelProfile Profile, JobBuilder Job)> _jobs = [];

    /// <summary>Creates a runner; relative output directories are resolved against <paramref name="rootDirectory"/>.</summary>
    public ModelwrightRunner(string rootDirectory, IFileSystem? fileSystem = null)
    {
        _root = Path.GetFullPath(rootDirectory);
        _fileSystem = fileSystem ?? PhysicalFileSystem.Instance;
    }

    /// <summary>Adds a profile and its emitters.</summary>
    public ModelwrightRunner Add(ModelProfile profile, Action<JobBuilder> configure)
    {
        var job = new JobBuilder();
        configure(job);
        _jobs.Add((profile, job));
        return this;
    }

    /// <summary>Runs in write mode.</summary>
    public RunResult Write() => Run(RunMode.Write);

    /// <summary>Runs in verify mode.</summary>
    public RunResult Verify() => Run(RunMode.Verify);

    /// <summary>Runs all profiles.</summary>
    public RunResult Run(RunMode mode)
    {
        var diagnostics = new List<Diagnostic>();
        var files = new List<FileResult>();

        foreach (var (profile, job) in _jobs)
        {
            var bag = new DiagnosticBag(profile.Name);
            var contracts = Build(profile, bag);
            if (contracts is not null && !bag.HasErrors)
                files.AddRange(EmitAndWrite(contracts, job, mode, bag));
            diagnostics.AddRange(bag.Items);
        }

        return new RunResult(mode, diagnostics, files);
    }

    /// <summary>Builds, resolves and validates a profile without emitting. Returns null when configuration throws.</summary>
    public static ContractSet? Build(ModelProfile profile, DiagnosticBag diagnostics)
    {
        Definitions.ProfileDefinition definition;
        try
        {
            definition = profile.BuildDefinition();
        }
        catch (Exception ex)
        {
            diagnostics.Error(DiagnosticCodes.ConfigurationFailed, $"Profile configuration failed: {ex.Message}");
            return null;
        }
        return ContractResolver.Resolve(definition, diagnostics);
    }

    private IEnumerable<FileResult> EmitAndWrite(ContractSet contracts, JobBuilder job, RunMode mode, DiagnosticBag bag)
    {
        var context = new EmitContext(contracts, bag);
        var outputs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (emitter, outputDirectory) in job.Emitters)
        {
            var directory = Path.GetFullPath(Path.Combine(_root, outputDirectory));
            directories.Add(directory);
            List<EmittedFile> emitted;
            try
            {
                emitted = emitter.Emit(context).ToList();
            }
            catch (Exception ex)
            {
                bag.Error(DiagnosticCodes.EmitterFailed, $"Emitter '{emitter.Name}' failed: {ex.Message}");
                continue;
            }

            foreach (var file in emitted)
            {
                var path = Path.GetFullPath(Path.Combine(directory, file.RelativePath));
                if (!outputs.TryAdd(path, file.Content))
                    bag.Error(DiagnosticCodes.DuplicateOutputFile, $"'{Relative(path)}' is produced more than once (emitter '{emitter.Name}').");
            }
        }

        if (job.SnapshotDirectory is { } snapshotDirectory)
        {
            var directory = Path.GetFullPath(Path.Combine(_root, snapshotDirectory));
            directories.Add(directory);
            var path = Path.GetFullPath(Path.Combine(directory, ContractSnapshot.FileName(contracts.ProfileName)));
            var snapshot = ContractSnapshot.From(contracts);

            if (TryReadSnapshot(path, bag, out var previous))
                CompatibilityChecker.Check(previous, snapshot, contracts.AcceptedBreakingChanges, bag);
            if (!outputs.TryAdd(path, ContractSnapshotJson.Write(snapshot, context.GeneratedMarker)))
                bag.Error(DiagnosticCodes.DuplicateOutputFile, $"'{Relative(path)}' is produced more than once (contract snapshot).");
        }
        else if (contracts.Policy != CompatibilityPolicy.Unrestricted || contracts.AcceptedBreakingChanges.Count > 0)
        {
            bag.Warning(DiagnosticCodes.NoSnapshot,
                "The profile sets a compatibility policy or accepts breaking changes, but the job keeps no contract snapshot: add job.Snapshot(directory).");
        }

        if (bag.HasErrors) return [];

        var results = new List<FileResult>();
        foreach (var (path, content) in outputs.OrderBy(o => o.Key, StringComparer.OrdinalIgnoreCase))
            results.Add(Apply(path, content, mode));

        foreach (var directory in directories.OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            foreach (var path in _fileSystem.EnumerateFiles(directory).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                if (outputs.ContainsKey(Path.GetFullPath(path))) continue;
                if (!_fileSystem.ReadAllText(path).Contains(context.GeneratedMarker, StringComparison.Ordinal)) continue;

                if (mode == RunMode.Write)
                {
                    _fileSystem.DeleteFile(path);
                    results.Add(new FileResult(Relative(path), FileStatus.Deleted));
                }
                else
                {
                    results.Add(new FileResult(Relative(path), FileStatus.Stale, "no longer generated by this profile"));
                }
            }
        }

        return results;
    }

    private FileResult Apply(string path, string content, RunMode mode)
    {
        var relative = Relative(path);
        if (!_fileSystem.FileExists(path))
        {
            if (mode == RunMode.Write) _fileSystem.WriteAllText(path, content);
            return new FileResult(relative, mode == RunMode.Write ? FileStatus.Created : FileStatus.Missing);
        }

        var existing = _fileSystem.ReadAllText(path);
        if (NormalizeNewLines(existing) == NormalizeNewLines(content))
            return new FileResult(relative, FileStatus.Unchanged);

        if (mode == RunMode.Write)
        {
            _fileSystem.WriteAllText(path, content);
            return new FileResult(relative, FileStatus.Updated);
        }
        return new FileResult(relative, FileStatus.Outdated, FirstDifference(existing, content));
    }

    // False only when the file exists but cannot be read; a missing snapshot (first run) yields null.
    private bool TryReadSnapshot(string path, DiagnosticBag bag, out ContractSnapshot? snapshot)
    {
        snapshot = null;
        if (!_fileSystem.FileExists(path)) return true;
        try
        {
            snapshot = ContractSnapshotJson.Read(_fileSystem.ReadAllText(path));
            return true;
        }
        catch (FormatException ex)
        {
            bag.Error(DiagnosticCodes.InvalidSnapshot,
                $"Contract snapshot '{Relative(path)}' cannot be read: {ex.Message} Restore it from version control.");
            return false;
        }
    }

    private string Relative(string path) => Path.GetRelativePath(_root, path).Replace('\\', '/');

    private static string NormalizeNewLines(string text) => text.Replace("\r\n", "\n");

    private static string FirstDifference(string existing, string expected)
    {
        var a = NormalizeNewLines(existing).Split('\n');
        var b = NormalizeNewLines(expected).Split('\n');
        for (var i = 0; i < Math.Max(a.Length, b.Length); i++)
        {
            var left = i < a.Length ? a[i] : "<end of file>";
            var right = i < b.Length ? b[i] : "<end of file>";
            if (left != right) return $"line {i + 1}: expected '{right.Trim()}', found '{left.Trim()}'";
        }
        return "content differs";
    }
}
