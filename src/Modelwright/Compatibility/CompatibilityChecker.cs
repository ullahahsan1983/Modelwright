using System;
using System.Collections.Generic;
using System.Linq;
using Modelwright.Diagnostics;

namespace Modelwright.Compatibility;

/// <summary>Kind of a <see cref="ContractChange"/>.</summary>
public enum ContractChangeKind
{
    /// <summary>A model was added.</summary>
    ModelAdded,
    /// <summary>A model was removed (or renamed).</summary>
    ModelRemoved,
    /// <summary>A property was appended after the existing ones.</summary>
    PropertyAdded,
    /// <summary>A property was added before an existing one, which shifts the positions after it.</summary>
    PropertyInserted,
    /// <summary>A property was removed (or renamed).</summary>
    PropertyRemoved,
    /// <summary>The type of a property changed.</summary>
    PropertyRetyped,
    /// <summary>The existing properties of a model are in a different order.</summary>
    PropertiesReordered,
    /// <summary>A nullable property became non-nullable.</summary>
    NullabilityTightened,
    /// <summary>A non-nullable property became nullable.</summary>
    NullabilityLoosened,
    /// <summary>An optional property became required.</summary>
    RequiredAdded,
    /// <summary>A required property became optional.</summary>
    RequiredRemoved,
    /// <summary>A property was marked obsolete or the marker was removed.</summary>
    ObsoleteChanged,
    /// <summary>An enum member was added.</summary>
    EnumMemberAdded,
    /// <summary>An enum member was removed (or renamed).</summary>
    EnumMemberRemoved,
    /// <summary>The value of an enum member changed.</summary>
    EnumMemberValueChanged,
}

/// <summary>Whether a <see cref="ContractChange"/> can break existing consumers.</summary>
public enum ContractChangeImpact
{
    /// <summary>Existing consumers keep working; allowed by <see cref="CompatibilityPolicy.AdditiveOnly"/>.</summary>
    Additive,
    /// <summary>Existing consumers may break.</summary>
    Breaking,
}

/// <summary>A difference between two contract snapshots.</summary>
/// <param name="Kind">Kind of change.</param>
/// <param name="Impact">Impact on existing consumers.</param>
/// <param name="Model">Model or enum name.</param>
/// <param name="Member">Property or enum member name, or null for a change of the model or enum itself.</param>
/// <param name="Description">Readable description, e.g. <c>type changed from Int32 to Int64</c>.</param>
public sealed record ContractChange(ContractChangeKind Kind, ContractChangeImpact Impact, string Model, string? Member, string Description)
{
    /// <summary><c>Model</c> or <c>Model.Member</c>.</summary>
    public string Subject => Member is null ? Model : Model + "." + Member;

    /// <inheritdoc />
    public override string ToString() => $"{Impact.ToString().ToLowerInvariant()} {Subject}: {Description}";
}

/// <summary>Compares contract snapshots and applies compatibility policies.</summary>
public static class CompatibilityChecker
{
    /// <summary>Lists the changes from <paramref name="previous"/> to <paramref name="current"/>.</summary>
    public static IReadOnlyList<ContractChange> Compare(ContractSnapshot previous, ContractSnapshot current)
    {
        var changes = new List<ContractChange>();

        foreach (var model in previous.Models.Where(m => current.FindModel(m.Name) is null))
            changes.Add(new(ContractChangeKind.ModelRemoved, ContractChangeImpact.Breaking, model.Name, null, "model removed"));

        foreach (var model in current.Models)
        {
            if (previous.FindModel(model.Name) is { } before)
                CompareProperties(before, model, changes);
            else
                changes.Add(new(ContractChangeKind.ModelAdded, ContractChangeImpact.Additive, model.Name, null, "model added"));
        }

        foreach (var e in current.Enums)
            if (previous.FindEnum(e.Name) is { } before)
                CompareEnum(before, e, changes);

        return changes;
    }

    /// <summary>Whether <paramref name="policy"/> rejects <paramref name="change"/> unless it is accepted.</summary>
    public static bool IsRejected(CompatibilityPolicy policy, ContractChange change) => policy switch
    {
        CompatibilityPolicy.Strict => true,
        CompatibilityPolicy.AdditiveOnly => change.Impact == ContractChangeImpact.Breaking,
        _ => false,
    };

    /// <summary>
    /// Reports the changes from <paramref name="previous"/> to <paramref name="current"/> under the policy
    /// and acceptances of <paramref name="current"/>'s profile: rejected changes as errors, accepted ones as
    /// warnings, allowed ones as information, and acceptances that match no rejected change as warnings.
    /// </summary>
    public static void Check(
        ContractSnapshot? previous,
        ContractSnapshot current,
        IReadOnlyList<BreakingChangeAcceptance> acceptances,
        DiagnosticBag diagnostics)
    {
        var changes = previous is null ? [] : Compare(previous, current);
        var used = new HashSet<BreakingChangeAcceptance>();

        foreach (var change in changes)
        {
            if (!IsRejected(current.Policy, change))
            {
                diagnostics.Info(DiagnosticCodes.ContractChanged, $"Contract change: {change.Description}.", change.Model, change.Member);
                continue;
            }

            var acceptance = acceptances.FirstOrDefault(a => a.Covers(change));
            if (acceptance is null)
            {
                diagnostics.Error(DiagnosticCodes.BreakingChange,
                    $"{Capitalize(change.Description)}: not allowed by the {current.Policy} policy. Revert it, or accept it with " +
                    $"AcceptBreakingChange(\"{change.Subject}\", \"<reason>\").",
                    change.Model, change.Member);
                continue;
            }

            used.Add(acceptance);
            diagnostics.Warning(DiagnosticCodes.BreakingChangeAccepted,
                $"{Capitalize(change.Description)}: accepted ({acceptance.Reason}).", change.Model, change.Member);
        }

        foreach (var acceptance in acceptances.Where(a => !used.Contains(a)))
        {
            diagnostics.Warning(DiagnosticCodes.UnusedAcceptance,
                $"AcceptBreakingChange(\"{acceptance.Subject}\") matches no rejected change; remove it once the snapshot with the change is committed.");
        }
    }

    private static void CompareProperties(SnapshotModel before, SnapshotModel after, List<ContractChange> changes)
    {
        var beforeNames = before.Properties.Select(p => p.Name).ToList();
        var afterNames = after.Properties.Select(p => p.Name).ToList();

        foreach (var name in beforeNames.Where(n => !afterNames.Contains(n)))
            changes.Add(new(ContractChangeKind.PropertyRemoved, ContractChangeImpact.Breaking, before.Name, name, "property removed"));

        var keptBefore = beforeNames.Where(afterNames.Contains).ToList();
        var keptAfter = afterNames.Where(beforeNames.Contains).ToList();
        if (!keptBefore.SequenceEqual(keptAfter))
        {
            changes.Add(new(ContractChangeKind.PropertiesReordered, ContractChangeImpact.Breaking, before.Name, null,
                $"properties reordered from ({string.Join(", ", keptBefore)}) to ({string.Join(", ", keptAfter)})"));
        }

        var lastKept = keptAfter.Count == 0 ? -1 : afterNames.IndexOf(keptAfter[^1]);
        for (var i = 0; i < after.Properties.Count; i++)
        {
            var property = after.Properties[i];
            if (beforeNames.Contains(property.Name))
            {
                CompareProperty(after.Name, before.Properties.First(p => p.Name == property.Name), property, changes);
            }
            else if (i < lastKept)
            {
                changes.Add(new(ContractChangeKind.PropertyInserted, ContractChangeImpact.Breaking, after.Name, property.Name,
                    $"property inserted before '{afterNames[i + 1]}' instead of appended"));
            }
            else
            {
                changes.Add(new(ContractChangeKind.PropertyAdded, ContractChangeImpact.Additive, after.Name, property.Name, "property added"));
            }
        }
    }

    private static void CompareProperty(string model, SnapshotProperty before, SnapshotProperty after, List<ContractChange> changes)
    {
        if (before.Type != after.Type)
        {
            changes.Add(new(ContractChangeKind.PropertyRetyped, ContractChangeImpact.Breaking, model, after.Name,
                $"type changed from {Display(before)} to {Display(after)}"));
        }
        else if (before.IsNullable != after.IsNullable)
        {
            changes.Add(after.IsNullable
                ? new(ContractChangeKind.NullabilityLoosened, ContractChangeImpact.Additive, model, after.Name, "became nullable")
                : new(ContractChangeKind.NullabilityTightened, ContractChangeImpact.Breaking, model, after.Name, "became non-nullable"));
        }

        if (before.IsRequired != after.IsRequired)
        {
            changes.Add(after.IsRequired
                ? new(ContractChangeKind.RequiredAdded, ContractChangeImpact.Breaking, model, after.Name, "became required")
                : new(ContractChangeKind.RequiredRemoved, ContractChangeImpact.Additive, model, after.Name, "is no longer required"));
        }

        if (before.IsObsolete != after.IsObsolete)
        {
            changes.Add(new(ContractChangeKind.ObsoleteChanged, ContractChangeImpact.Additive, model, after.Name,
                after.IsObsolete ? "marked obsolete" : "no longer obsolete"));
        }
    }

    private static void CompareEnum(SnapshotEnum before, SnapshotEnum after, List<ContractChange> changes)
    {
        foreach (var member in before.Members)
        {
            var match = after.Members.FirstOrDefault(m => m.Name == member.Name);
            if (match is null)
            {
                changes.Add(new(ContractChangeKind.EnumMemberRemoved, ContractChangeImpact.Breaking, before.Name, member.Name, "enum member removed"));
            }
            else if (match.Value != member.Value)
            {
                changes.Add(new(ContractChangeKind.EnumMemberValueChanged, ContractChangeImpact.Breaking, before.Name, member.Name,
                    $"enum value changed from {member.Value} to {match.Value}"));
            }
        }

        foreach (var member in after.Members.Where(m => before.Members.All(b => b.Name != m.Name)))
            changes.Add(new(ContractChangeKind.EnumMemberAdded, ContractChangeImpact.Additive, after.Name, member.Name, "enum member added"));
    }

    private static string Display(SnapshotProperty property) => property.Type + (property.IsNullable ? "?" : "");

    private static string Capitalize(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}
