using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Modelwright.Compatibility;

namespace Modelwright.Metadata;

/// <summary>
/// The resolved, immutable intermediate representation (IR) of one profile.
/// Everything downstream of the builder (validators, emitters) consumes only this.
/// </summary>
public sealed class ContractSet
{
    private readonly Dictionary<string, ContractModel> _byName;

    /// <summary>Creates a contract set.</summary>
    public ContractSet(string profileName, IReadOnlyList<ContractModel> models)
        : this(profileName, models, CompatibilityPolicy.Unrestricted, [])
    {
    }

    /// <summary>Creates a contract set with a compatibility policy and accepted breaking changes.</summary>
    public ContractSet(
        string profileName,
        IReadOnlyList<ContractModel> models,
        CompatibilityPolicy policy,
        IReadOnlyList<BreakingChangeAcceptance> acceptedBreakingChanges)
    {
        ProfileName = profileName;
        Models = models;
        Policy = policy;
        AcceptedBreakingChanges = acceptedBreakingChanges;
        _byName = new Dictionary<string, ContractModel>(StringComparer.Ordinal);
        foreach (var model in models) _byName.TryAdd(model.Name, model);
        _enums = new Lazy<IReadOnlyList<ContractEnum>>(() => ContractEnum.Collect(models));
    }

    private readonly Lazy<IReadOnlyList<ContractEnum>> _enums;

    /// <summary>Enums used by the models (also inside collections and dictionaries), ordered by name.</summary>
    public IReadOnlyList<ContractEnum> Enums => _enums.Value;

    /// <summary>Finds the enum entry of <paramref name="enumType"/>.</summary>
    public ContractEnum? FindEnum(Type enumType) => Enums.FirstOrDefault(e => e.ClrType == enumType);

    /// <summary>Name of the profile this set was built from.</summary>
    public string ProfileName { get; }

    /// <summary>Changes allowed against the committed contract snapshot.</summary>
    public CompatibilityPolicy Policy { get; }

    /// <summary>Changes accepted although <see cref="Policy"/> rejects them.</summary>
    public IReadOnlyList<BreakingChangeAcceptance> AcceptedBreakingChanges { get; }

    /// <summary>Models in declaration order.</summary>
    public IReadOnlyList<ContractModel> Models { get; }

    /// <summary>Finds a model by contract name.</summary>
    public ContractModel? FindModel(string name) => _byName.TryGetValue(name, out var m) ? m : null;
}

/// <summary>A contract model (one generated type).</summary>
public sealed class ContractModel
{
    /// <summary>Creates a contract model.</summary>
    public ContractModel(
        string name,
        Type sourceType,
        IReadOnlyList<ContractProperty> properties,
        string? documentation = null,
        IReadOnlyDictionary<string, object?>? annotations = null)
    {
        Name = name;
        SourceType = sourceType;
        Properties = properties;
        Documentation = documentation;
        Annotations = annotations ?? EmptyAnnotations.Instance;
    }

    /// <summary>Contract (output) name.</summary>
    public string Name { get; }

    /// <summary>Source type the model was configured from.</summary>
    public Type SourceType { get; }

    /// <summary>Properties in contract order.</summary>
    public IReadOnlyList<ContractProperty> Properties { get; }

    /// <summary>Documentation text, if any.</summary>
    public string? Documentation { get; }

    /// <summary>Free-form metadata for conventions and emitters.</summary>
    public IReadOnlyDictionary<string, object?> Annotations { get; }

    /// <inheritdoc />
    public override string ToString() => $"{Name} ({Properties.Count} properties)";
}

/// <summary>A property of a contract model.</summary>
public sealed class ContractProperty
{
    /// <summary>Creates a contract property.</summary>
    public ContractProperty(
        string name,
        TypeRef type,
        int order,
        MemberInfo? sourceMember = null,
        bool isRequired = false,
        string? documentation = null,
        bool isObsolete = false,
        string? obsoleteMessage = null,
        IReadOnlyDictionary<string, object?>? annotations = null,
        MappingKind mapping = MappingKind.Source,
        IReadOnlyList<MemberInfo>? sourcePath = null)
    {
        Name = name;
        Type = type;
        Order = order;
        SourceMember = sourceMember;
        IsRequired = isRequired;
        Documentation = documentation;
        IsObsolete = isObsolete;
        ObsoleteMessage = obsoleteMessage;
        Annotations = annotations ?? EmptyAnnotations.Instance;
        Mapping = mapping;
        SourcePath = sourcePath ?? (sourceMember is null ? Array.Empty<MemberInfo>() : new[] { sourceMember });
    }

    /// <summary>Contract (output) name.</summary>
    public string Name { get; }

    /// <summary>Resolved type.</summary>
    public TypeRef Type { get; }

    /// <summary>1-based position within the model; stable contract order.</summary>
    public int Order { get; }

    /// <summary>Source member, or null for computed properties.</summary>
    public MemberInfo? SourceMember { get; }

    /// <summary>True when the property has no source member.</summary>
    public bool IsComputed => SourceMember is null;

    /// <summary>Whether the property must be present (and non-null) in payloads.</summary>
    public bool IsRequired { get; }

    /// <summary>Documentation text, if any.</summary>
    public string? Documentation { get; }

    /// <summary>Whether the property is marked obsolete.</summary>
    public bool IsObsolete { get; }

    /// <summary>Obsolete message, if any.</summary>
    public string? ObsoleteMessage { get; }

    /// <summary>How mapping emitters treat the property.</summary>
    public MappingKind Mapping { get; }

    /// <summary>
    /// Member path on the source type the value is mapped from (for <see cref="MappingKind.Source"/>).
    /// Defaults to the source member; empty for a computed property without an explicit path.
    /// </summary>
    public IReadOnlyList<MemberInfo> SourcePath { get; }

    /// <summary>Free-form metadata for conventions and emitters.</summary>
    public IReadOnlyDictionary<string, object?> Annotations { get; }

    /// <inheritdoc />
    public override string ToString() => $"{Order}: {Name} {Type}";
}

internal static class EmptyAnnotations
{
    public static readonly IReadOnlyDictionary<string, object?> Instance = new Dictionary<string, object?>();

    public static IReadOnlyDictionary<string, object?> Copy(IDictionary<string, object?> source) =>
        source.Count == 0 ? Instance : source.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
}

/// <summary>How mapping emitters treat a contract property.</summary>
public enum MappingKind
{
    /// <summary>Mapped from <see cref="ContractProperty.SourcePath"/> (the source member by default).</summary>
    Source,
    /// <summary>Deliberately left unmapped: mapping emitters emit an explicit ignore.</summary>
    Ignore,
    /// <summary>Mapped by hand-written configuration: mapping emitters leave the property alone.</summary>
    Manual,
}
