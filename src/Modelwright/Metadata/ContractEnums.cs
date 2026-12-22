using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Modelwright.Metadata;

/// <summary>An enum used by the models of a contract set (see <see cref="ContractSet.Enums"/>).</summary>
/// <param name="ClrType">The enum type.</param>
/// <param name="Name">
/// Contract name: the simple type name, or the full name (with <c>.</c> for nesting) when enums of the set
/// share a simple name.
/// </param>
/// <param name="Members">Members ordered by value, then name.</param>
public sealed record ContractEnum(Type ClrType, string Name, IReadOnlyList<ContractEnumMember> Members)
{
    /// <summary>Whether the enum is a <see cref="FlagsAttribute"/> enum.</summary>
    public bool IsFlags => ClrType.IsDefined(typeof(FlagsAttribute), inherit: false);

    internal static IReadOnlyList<ContractEnum> Collect(IEnumerable<ContractModel> models)
    {
        var types = new List<Type>();
        foreach (var property in models.SelectMany(m => m.Properties))
            CollectTypes(property.Type, types);

        return types
            .GroupBy(t => t.Name)
            .SelectMany(group => group.Select(type => new ContractEnum(
                type,
                group.Count() == 1 ? type.Name : (type.FullName ?? type.Name).Replace('+', '.'),
                ReadMembers(type))))
            .OrderBy(e => e.Name, StringComparer.Ordinal)
            .ToList();
    }

    private static void CollectTypes(TypeRef type, List<Type> types)
    {
        switch (type)
        {
            case EnumTypeRef e when !types.Contains(e.ClrType):
                types.Add(e.ClrType);
                break;
            case CollectionTypeRef c:
                CollectTypes(c.Element, types);
                break;
            case DictionaryTypeRef d:
                CollectTypes(d.Key, types);
                CollectTypes(d.Value, types);
                break;
        }
    }

    private static List<ContractEnumMember> ReadMembers(Type enumType)
    {
        var unsigned = Enum.GetUnderlyingType(enumType) == typeof(ulong);
        return enumType.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => new ContractEnumMember(f.Name, ToInt64(f.GetRawConstantValue()!, unsigned)))
            .OrderBy(m => m.Value)
            .ThenBy(m => m.Name, StringComparer.Ordinal)
            .ToList();
    }

    private static long ToInt64(object value, bool unsigned) =>
        unsigned ? unchecked((long)Convert.ToUInt64(value)) : Convert.ToInt64(value);
}

/// <summary>A member of a <see cref="ContractEnum"/>.</summary>
/// <param name="Name">Member name.</param>
/// <param name="Value">Numeric value (a <c>ulong</c> enum value above <see cref="long.MaxValue"/> wraps around).</param>
public sealed record ContractEnumMember(string Name, long Value);
