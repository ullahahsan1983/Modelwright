using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Modelwright.Metadata;

namespace Modelwright.Mapping;

/// <summary>How a mapping emitter treats one contract property in the source → contract direction.</summary>
public enum ForwardMappingKind
{
    /// <summary>Same name as its source member: mappers find it by naming convention.</summary>
    Convention,
    /// <summary>Mapped from <see cref="ForwardMapping.SourcePath"/> (a renamed member or a <c>MapFrom</c> path).</summary>
    Path,
    /// <summary><c>NotMapped()</c>: explicitly ignored.</summary>
    Ignore,
    /// <summary><c>MapManually()</c>: configured by hand.</summary>
    Manual,
    /// <summary>A computed property without a mapping source.</summary>
    Missing,
}

/// <summary>The source → contract mapping of one property.</summary>
/// <param name="Property">Contract property.</param>
/// <param name="Kind">How it is mapped.</param>
/// <param name="SourcePath">Source member path for <see cref="ForwardMappingKind.Convention"/> and <see cref="ForwardMappingKind.Path"/>.</param>
public sealed record ForwardMapping(ContractProperty Property, ForwardMappingKind Kind, IReadOnlyList<MemberInfo> SourcePath);

/// <summary>How a mapping emitter treats one contract property in the contract → source direction.</summary>
public enum ReverseMappingKind
{
    /// <summary>Written back to the source member of the same name: mappers find it by naming convention.</summary>
    Convention,
    /// <summary>Written back to <see cref="ReverseMapping.SourceMember"/>, whose name differs from the property.</summary>
    Member,
    /// <summary><c>MapManually()</c>: configured by hand.</summary>
    Manual,
    /// <summary>
    /// Not written back: computed, mapped from a path, ignored, or its source member is read-only.
    /// <see cref="ReverseMapping.SourceMember"/> is set when the source type has a writable member with the
    /// property's name, which mappers would otherwise fill by convention.
    /// </summary>
    NotReversible,
}

/// <summary>The contract → source mapping of one property.</summary>
/// <param name="Property">Contract property.</param>
/// <param name="Kind">How it is mapped back.</param>
/// <param name="SourceMember">Target member on the source type, see <see cref="ReverseMappingKind"/>.</param>
public sealed record ReverseMapping(ContractProperty Property, ReverseMappingKind Kind, MemberInfo? SourceMember);

/// <summary>Language-neutral analysis of the mapping metadata of a model, shared by mapping emitters.</summary>
public static class MappingPlan
{
    /// <summary>Source → contract mapping of each property, in contract order.</summary>
    public static IReadOnlyList<ForwardMapping> Forward(ContractModel model) =>
        model.Properties.Select(property => property.Mapping switch
        {
            MappingKind.Ignore => new ForwardMapping(property, ForwardMappingKind.Ignore, []),
            MappingKind.Manual => new ForwardMapping(property, ForwardMappingKind.Manual, []),
            _ when property.SourcePath.Count == 0 => new ForwardMapping(property, ForwardMappingKind.Missing, []),
            _ when property.SourcePath.Count == 1 && property.SourcePath[0].Name == property.Name =>
                new ForwardMapping(property, ForwardMappingKind.Convention, property.SourcePath),
            _ => new ForwardMapping(property, ForwardMappingKind.Path, property.SourcePath),
        }).ToList();

    /// <summary>Contract → source mapping of each property, in contract order.</summary>
    public static IReadOnlyList<ReverseMapping> Reverse(ContractModel model)
    {
        static bool IsReversible(ContractProperty p) =>
            p.Mapping == MappingKind.Source && p.SourcePath.Count == 1 && IsWritable(p.SourcePath[0]);

        // Source members another property writes back to must not be ignored on behalf of a same-named property.
        var targets = new HashSet<string>(
            model.Properties.Where(IsReversible).Select(p => p.SourcePath[0].Name), StringComparer.Ordinal);

        return model.Properties.Select(property =>
        {
            if (property.Mapping == MappingKind.Manual)
                return new ReverseMapping(property, ReverseMappingKind.Manual, null);

            if (IsReversible(property))
            {
                var member = property.SourcePath[0];
                return new ReverseMapping(property, member.Name == property.Name ? ReverseMappingKind.Convention : ReverseMappingKind.Member, member);
            }

            var sameName = targets.Contains(property.Name) ? null : WritableMember(model.SourceType, property.Name);
            return new ReverseMapping(property, ReverseMappingKind.NotReversible, sameName);
        }).ToList();
    }

    private static MemberInfo? WritableMember(Type type, string name) =>
        type.GetMember(name, MemberTypes.Property | MemberTypes.Field, BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(IsWritable);

    private static bool IsWritable(MemberInfo member) => member switch
    {
        PropertyInfo p => p.GetSetMethod() is not null && p.GetIndexParameters().Length == 0,
        FieldInfo f => !f.IsInitOnly && !f.IsLiteral,
        _ => false,
    };
}
