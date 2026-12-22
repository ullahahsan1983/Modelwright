using System;

namespace Modelwright.Compatibility;

/// <summary>Which contract changes a profile allows against its committed snapshot.</summary>
public enum CompatibilityPolicy
{
    /// <summary>Any change is allowed (internal contracts). Changes are reported as information only.</summary>
    Unrestricted,
    /// <summary>
    /// Only additive changes are allowed: new models, new properties appended after the existing ones,
    /// looser nullability, dropping <c>Required</c>, obsolete markers and new enum members.
    /// </summary>
    AdditiveOnly,
    /// <summary>Every change must be accepted with <see cref="ProfileBuilder.AcceptBreakingChange"/>.</summary>
    Strict,
}

/// <summary>
/// Accepts the changes to one model, property or enum that the profile's policy would otherwise reject.
/// </summary>
/// <param name="Subject">
/// <c>Model</c> (every change of the model and its properties), <c>Model.Property</c>, <c>Enum</c> or
/// <c>Enum.Member</c>, by contract name.
/// </param>
/// <param name="Reason">Why the change is acceptable; shown in the run report.</param>
public sealed record BreakingChangeAcceptance(string Subject, string Reason)
{
    /// <summary>True when the acceptance covers <paramref name="change"/>.</summary>
    public bool Covers(ContractChange change) =>
        string.Equals(Subject, change.Subject, StringComparison.Ordinal)
        || string.Equals(Subject, change.Model, StringComparison.Ordinal);
}
