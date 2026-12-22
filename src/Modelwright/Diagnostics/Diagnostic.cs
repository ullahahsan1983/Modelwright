using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Modelwright.Diagnostics;

/// <summary>Severity of a <see cref="Diagnostic"/>.</summary>
public enum DiagnosticSeverity
{
    /// <summary>Informational; never fails a run.</summary>
    Info,
    /// <summary>Something that is likely unintended; does not fail a run.</summary>
    Warning,
    /// <summary>Prevents generation for the affected profile and fails the run.</summary>
    Error,
}

/// <summary>A message produced while building, validating or emitting a contract set.</summary>
/// <param name="Code">Stable diagnostic code, see <see cref="DiagnosticCodes"/>.</param>
/// <param name="Severity">Severity.</param>
/// <param name="Message">Human-readable message.</param>
/// <param name="Profile">Profile name, when applicable.</param>
/// <param name="Model">Contract model name, when applicable.</param>
/// <param name="Property">Contract property name, when applicable.</param>
public sealed record Diagnostic(
    string Code,
    DiagnosticSeverity Severity,
    string Message,
    string? Profile = null,
    string? Model = null,
    string? Property = null)
{
    /// <summary>Formats the diagnostic as <c>error MW0002 [Profile] Model.Property: message</c>.</summary>
    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.Append(Severity.ToString().ToLowerInvariant()).Append(' ').Append(Code);
        if (Profile is not null) sb.Append(" [").Append(Profile).Append(']');
        if (Model is not null)
        {
            sb.Append(' ').Append(Model);
            if (Property is not null) sb.Append('.').Append(Property);
        }
        sb.Append(": ").Append(Message);
        return sb.ToString();
    }
}

/// <summary>Collects diagnostics for one profile.</summary>
public sealed class DiagnosticBag
{
    private readonly List<Diagnostic> _items = [];

    /// <summary>Creates a bag whose diagnostics are attributed to <paramref name="profile"/>.</summary>
    public DiagnosticBag(string? profile = null) => Profile = profile;

    /// <summary>Profile the diagnostics are attributed to.</summary>
    public string? Profile { get; }

    /// <summary>All diagnostics reported so far.</summary>
    public IReadOnlyList<Diagnostic> Items => _items;

    /// <summary>True when at least one error was reported.</summary>
    public bool HasErrors => _items.Any(d => d.Severity == DiagnosticSeverity.Error);

    /// <summary>Adds a diagnostic; the profile is filled in when missing.</summary>
    public void Add(Diagnostic diagnostic) =>
        _items.Add(diagnostic.Profile is null && Profile is not null ? diagnostic with { Profile = Profile } : diagnostic);

    /// <summary>Reports an error.</summary>
    public void Error(string code, string message, string? model = null, string? property = null) =>
        Add(new Diagnostic(code, DiagnosticSeverity.Error, message, Profile, model, property));

    /// <summary>Reports a warning.</summary>
    public void Warning(string code, string message, string? model = null, string? property = null) =>
        Add(new Diagnostic(code, DiagnosticSeverity.Warning, message, Profile, model, property));

    /// <summary>Reports an informational message.</summary>
    public void Info(string code, string message, string? model = null, string? property = null) =>
        Add(new Diagnostic(code, DiagnosticSeverity.Info, message, Profile, model, property));
}

/// <summary>Diagnostic codes reported by the Modelwright core.</summary>
public static class DiagnosticCodes
{
    /// <summary>Profile configuration threw an exception.</summary>
    public const string ConfigurationFailed = "MW0000";
    /// <summary>Two models in a profile have the same contract name.</summary>
    public const string DuplicateModelName = "MW0001";
    /// <summary>A property type could not be resolved to a contract type.</summary>
    public const string UnresolvedType = "MW0002";
    /// <summary>Two properties in a model have the same contract name.</summary>
    public const string DuplicatePropertyName = "MW0003";
    /// <summary>A placement anchor (<c>After</c>/<c>Before</c>) does not exist in the model.</summary>
    public const string PlacementAnchorNotFound = "MW0004";
    /// <summary>A model or property name is not a valid identifier.</summary>
    public const string InvalidIdentifier = "MW0005";
    /// <summary><c>IncludeAll()</c> is in use (migration aid; exposure is not explicit).</summary>
    public const string IncludeAllInUse = "MW0006";
    /// <summary>A model has no properties.</summary>
    public const string EmptyModel = "MW0010";
    /// <summary>Two emitters produced the same output file.</summary>
    public const string DuplicateOutputFile = "MW0011";
    /// <summary>An emitter threw an exception.</summary>
    public const string EmitterFailed = "MW0012";
    /// <summary>A contract change the profile's compatibility policy rejects.</summary>
    public const string BreakingChange = "MW0020";
    /// <summary>A contract change the policy allows (informational).</summary>
    public const string ContractChanged = "MW0021";
    /// <summary>A rejected change accepted with <c>AcceptBreakingChange</c>.</summary>
    public const string BreakingChangeAccepted = "MW0022";
    /// <summary>An <c>AcceptBreakingChange</c> entry that matches no rejected change.</summary>
    public const string UnusedAcceptance = "MW0023";
    /// <summary>The committed contract snapshot cannot be read.</summary>
    public const string InvalidSnapshot = "MW0024";
    /// <summary>A policy or acceptance is configured but the job writes no contract snapshot.</summary>
    public const string NoSnapshot = "MW0025";
}
