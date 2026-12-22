using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Modelwright.Compatibility;
using Modelwright.Conventions;
using Modelwright.Metadata;
using Modelwright.Validation;

namespace Modelwright.Definitions;

/// <summary>
/// Mutable configuration state of a profile, produced by <see cref="ProfileBuilder"/>.
/// Model conventions may modify definitions before they are resolved into a <see cref="ContractSet"/>.
/// </summary>
public sealed class ProfileDefinition
{
    internal ProfileDefinition(string name) => Name = name;

    /// <summary>Profile name.</summary>
    public string Name { get; }

    /// <summary>Models in declaration order.</summary>
    public List<ModelDefinition> Models { get; } = [];

    /// <summary>Conventions applied to model definitions before resolution, in order.</summary>
    public List<IModelConvention> ModelConventions { get; } = [];

    /// <summary>Type conventions consulted before the built-in type resolution, in order.</summary>
    public List<ITypeConvention> TypeConventions { get; } = [];

    /// <summary>Additional validators run on the resolved contract set.</summary>
    public List<IContractValidator> Validators { get; } = [];

    /// <summary>Member filters for <c>IncludeAll()</c>: a member is skipped when any filter returns true.</summary>
    public List<Func<Type, PropertyInfo, bool>> IncludeAllExclusions { get; } = [];

    /// <summary>Changes allowed against the committed contract snapshot.</summary>
    public CompatibilityPolicy Policy { get; set; } = CompatibilityPolicy.Unrestricted;

    /// <summary>Changes accepted although the policy rejects them.</summary>
    public List<BreakingChangeAcceptance> AcceptedBreakingChanges { get; } = [];

    /// <summary>Finds the model configured for <paramref name="sourceType"/>.</summary>
    public ModelDefinition? FindModel(Type sourceType) => Models.FirstOrDefault(m => m.SourceType == sourceType);
}

/// <summary>Mutable configuration state of one model.</summary>
public sealed class ModelDefinition
{
    internal ModelDefinition(Type sourceType)
    {
        SourceType = sourceType;
        Name = sourceType.Name;
    }

    /// <summary>Source type.</summary>
    public Type SourceType { get; }

    /// <summary>Contract name (defaults to the source type name).</summary>
    public string Name { get; set; }

    /// <summary>Documentation text.</summary>
    public string? Documentation { get; set; }

    /// <summary>Explicitly declared properties in declaration order.</summary>
    public List<PropertyDefinition> Properties { get; } = [];

    /// <summary>Whether undeclared public members are appended (migration aid).</summary>
    public bool IncludeAll { get; set; }

    /// <summary>Source member names excluded from <see cref="IncludeAll"/> expansion.</summary>
    public HashSet<string> ExcludedMembers { get; } = new(StringComparer.Ordinal);

    /// <summary>Free-form metadata for conventions and emitters.</summary>
    public IDictionary<string, object?> Annotations { get; } = new Dictionary<string, object?>(StringComparer.Ordinal);

    /// <summary>Finds a declared property by source member name.</summary>
    public PropertyDefinition? FindBySourceMember(string memberName) =>
        Properties.FirstOrDefault(p => p.SourceMember?.Name == memberName);

    /// <summary>Finds a declared property by contract name.</summary>
    public PropertyDefinition? FindByName(string name) => Properties.FirstOrDefault(p => p.Name == name);
}

/// <summary>Where a property is placed relative to declaration order.</summary>
public enum PlacementKind
{
    /// <summary>Declaration order.</summary>
    Declared,
    /// <summary>First property of the model.</summary>
    First,
    /// <summary>Immediately after the anchor.</summary>
    After,
    /// <summary>Immediately before the anchor.</summary>
    Before,
}

/// <summary>Placement of a property relative to another one.</summary>
/// <param name="Kind">Placement kind.</param>
/// <param name="Anchor">Source member name or contract name of the anchor property.</param>
public sealed record Placement(PlacementKind Kind, string? Anchor = null)
{
    /// <summary>Declaration order.</summary>
    public static readonly Placement Declared = new(PlacementKind.Declared);
}

/// <summary>Mutable configuration state of one property.</summary>
public sealed class PropertyDefinition
{
    internal PropertyDefinition(MemberInfo sourceMember)
    {
        SourceMember = sourceMember;
        Name = sourceMember.Name;
    }

    internal PropertyDefinition(string name, Type computedType)
    {
        Name = name;
        ComputedType = computedType;
    }

    /// <summary>Source member, or null for computed properties.</summary>
    public MemberInfo? SourceMember { get; }

    /// <summary>CLR type of a computed property.</summary>
    public Type? ComputedType { get; }

    /// <summary>Contract name (defaults to the source member name).</summary>
    public string Name { get; set; }

    /// <summary>Documentation text.</summary>
    public string? Documentation { get; set; }

    /// <summary>Whether the property is required.</summary>
    public bool IsRequired { get; set; }

    /// <summary>Explicit nullability; null keeps the resolved nullability.</summary>
    public bool? Nullable { get; set; }

    /// <summary>CLR type to resolve instead of the member type.</summary>
    public Type? TypeOverride { get; set; }

    /// <summary>Contract type to use as-is instead of resolving.</summary>
    public TypeRef? TypeRefOverride { get; set; }

    /// <summary>Whether the property is obsolete.</summary>
    public bool IsObsolete { get; set; }

    /// <summary>Obsolete message.</summary>
    public string? ObsoleteMessage { get; set; }

    /// <summary>Placement relative to other properties.</summary>
    public Placement Placement { get; set; } = Placement.Declared;

    /// <summary>How mapping emitters treat the property.</summary>
    public MappingKind Mapping { get; set; } = MappingKind.Source;

    /// <summary>Source member path to map from; null maps from <see cref="SourceMember"/>.</summary>
    public IReadOnlyList<MemberInfo>? MapFromPath { get; set; }

    /// <summary>Free-form metadata for conventions and emitters.</summary>
    public IDictionary<string, object?> Annotations { get; } = new Dictionary<string, object?>(StringComparer.Ordinal);

    /// <summary>CLR type of the source member or computed value.</summary>
    public Type ClrType => ComputedType ?? SourceMember switch
    {
        PropertyInfo p => p.PropertyType,
        FieldInfo f => f.FieldType,
        _ => typeof(object),
    };

    /// <summary>True when the property matches <paramref name="anchor"/> by source member or contract name.</summary>
    public bool Matches(string anchor) => SourceMember?.Name == anchor || Name == anchor;
}
