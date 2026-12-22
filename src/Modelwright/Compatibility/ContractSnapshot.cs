using System;
using System.Collections.Generic;
using System.Linq;
using Modelwright.Metadata;

namespace Modelwright.Compatibility;

/// <summary>
/// The wire shape of a profile: models, property names, order, types, nullability, required and obsolete
/// flags, and the members of the enums it uses. Documentation and mapping metadata are not part of it.
/// Committed as <c>&lt;Profile&gt;.contract.json</c> and compared with the next run.
/// </summary>
/// <param name="Profile">Profile name.</param>
/// <param name="Policy">Policy the profile had when the snapshot was taken.</param>
/// <param name="Models">Models in declaration order.</param>
/// <param name="Enums">Enums used by the models, ordered by name.</param>
public sealed record ContractSnapshot(
    string Profile,
    CompatibilityPolicy Policy,
    IReadOnlyList<SnapshotModel> Models,
    IReadOnlyList<SnapshotEnum> Enums)
{
    /// <summary>File name of the snapshot of <paramref name="profileName"/>.</summary>
    public static string FileName(string profileName) => profileName + ".contract.json";

    /// <summary>Takes the snapshot of a resolved contract set.</summary>
    public static ContractSnapshot From(ContractSet contracts)
    {
        var enumNames = contracts.Enums.ToDictionary(e => e.ClrType, e => e.Name);
        var models = contracts.Models
            .Select(m => new SnapshotModel(m.Name, m.Properties
                .Select(p => new SnapshotProperty(
                    p.Name, SnapshotTypes.Render(p.Type, enumNames, includeNullable: false),
                    p.Type.IsNullable, p.IsRequired, p.IsObsolete))
                .ToList()))
            .ToList();
        var enums = contracts.Enums
            .Select(e => new SnapshotEnum(e.Name, e.Members.Select(m => new SnapshotEnumMember(m.Name, m.Value)).ToList()))
            .ToList();
        return new ContractSnapshot(contracts.ProfileName, contracts.Policy, models, enums);
    }

    /// <summary>Finds a model by name.</summary>
    public SnapshotModel? FindModel(string name) => Models.FirstOrDefault(m => m.Name == name);

    /// <summary>Finds an enum by name.</summary>
    public SnapshotEnum? FindEnum(string name) => Enums.FirstOrDefault(e => e.Name == name);
}

/// <summary>A model in a <see cref="ContractSnapshot"/>.</summary>
/// <param name="Name">Contract name.</param>
/// <param name="Properties">Properties in contract order.</param>
public sealed record SnapshotModel(string Name, IReadOnlyList<SnapshotProperty> Properties);

/// <summary>A property in a <see cref="ContractSnapshot"/>.</summary>
/// <param name="Name">Contract name.</param>
/// <param name="Type">
/// Type without its own nullability: a primitive kind (<c>Int32</c>), a model or enum name, a CLR or named
/// type name, <c>[Element]</c> or <c>{Key: Value}</c>; nested types carry a <c>?</c> when nullable.
/// </param>
/// <param name="IsNullable">Whether the value may be null.</param>
/// <param name="IsRequired">Whether the property is required.</param>
/// <param name="IsObsolete">Whether the property is obsolete.</param>
public sealed record SnapshotProperty(string Name, string Type, bool IsNullable, bool IsRequired, bool IsObsolete);

/// <summary>An enum in a <see cref="ContractSnapshot"/>.</summary>
/// <param name="Name">Enum name.</param>
/// <param name="Members">Members ordered by value.</param>
public sealed record SnapshotEnum(string Name, IReadOnlyList<SnapshotEnumMember> Members);

/// <summary>An enum member in a <see cref="ContractSnapshot"/>.</summary>
/// <param name="Name">Member name.</param>
/// <param name="Value">Numeric value.</param>
public sealed record SnapshotEnumMember(string Name, long Value);

internal static class SnapshotTypes
{
    public static string Render(TypeRef type, IReadOnlyDictionary<Type, string> enumNames, bool includeNullable = true)
    {
        var text = type switch
        {
            PrimitiveTypeRef p => p.Kind.ToString(),
            ModelTypeRef m => m.ModelName,
            EnumTypeRef e => enumNames.TryGetValue(e.ClrType, out var name) ? name : e.ClrType.Name,
            ExternalTypeRef x => ClrName(x.ClrType),
            NamedTypeRef n => n.Namespace is null ? n.Name : n.Namespace + "." + n.Name,
            CollectionTypeRef c => "[" + Render(c.Element, enumNames) + "]",
            DictionaryTypeRef d => "{" + Render(d.Key, enumNames) + ": " + Render(d.Value, enumNames) + "}",
            UnresolvedTypeRef u => "?" + u.ClrType.Name,
            _ => type.ToString(),
        };
        return includeNullable && type.IsNullable ? text + "?" : text;
    }

    private static string ClrName(Type type)
    {
        var name = (type.IsGenericType ? type.GetGenericTypeDefinition().FullName : type.FullName) ?? type.Name;
        name = name.Replace('+', '.');
        if (!type.IsGenericType) return name;
        var tick = name.IndexOf('`');
        return (tick < 0 ? name : name[..tick]) + "<" + string.Join(", ", type.GetGenericArguments().Select(ClrName)) + ">";
    }
}
