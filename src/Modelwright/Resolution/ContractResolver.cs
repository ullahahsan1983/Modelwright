using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Modelwright.Conventions;
using Modelwright.Definitions;
using Modelwright.Diagnostics;
using Modelwright.Metadata;
using Modelwright.Validation;

namespace Modelwright.Resolution;

/// <summary>Turns a <see cref="ProfileDefinition"/> into a validated <see cref="ContractSet"/>.</summary>
public static class ContractResolver
{
    /// <summary>Applies conventions, resolves order and types, and runs all validators.</summary>
    public static ContractSet Resolve(ProfileDefinition profile, DiagnosticBag diagnostics)
    {
        foreach (var model in profile.Models)
            foreach (var convention in profile.ModelConventions)
                convention.Apply(model, profile, diagnostics);

        var types = new TypeResolver(profile);
        var models = new List<ContractModel>(profile.Models.Count);

        foreach (var model in profile.Models)
        {
            var ordered = OrderProperties(profile, model, diagnostics);
            var properties = new List<ContractProperty>(ordered.Count);

            for (var i = 0; i < ordered.Count; i++)
            {
                var p = ordered[i];
                var type = p.TypeRefOverride ?? types.Resolve(p.TypeOverride ?? p.ClrType);
                if (p.Nullable is { } nullable) type = type.WithNullable(nullable);

                foreach (var unresolved in Unresolved(type))
                {
                    diagnostics.Error(DiagnosticCodes.UnresolvedType,
                        $"Type '{unresolved.ClrType.FullName}' is not a declared model, primitive, enum or collection. " +
                        "Declare it as a model, or use MapType/ExternalType/AsType.",
                        model.Name, p.Name);
                }

                properties.Add(new ContractProperty(
                    p.Name, type, i + 1, p.SourceMember, p.IsRequired, p.Documentation,
                    p.IsObsolete, p.ObsoleteMessage, EmptyAnnotations.Copy(p.Annotations), p.Mapping, p.MapFromPath));
            }

            models.Add(new ContractModel(model.Name, model.SourceType, properties, model.Documentation,
                EmptyAnnotations.Copy(model.Annotations)));
        }

        var set = new ContractSet(profile.Name, models, profile.Policy, profile.AcceptedBreakingChanges.ToList());
        foreach (var validator in BuiltInValidators.All.Concat(profile.Validators))
            validator.Validate(set, diagnostics);
        return set;
    }

    private static List<PropertyDefinition> OrderProperties(ProfileDefinition profile, ModelDefinition model, DiagnosticBag diagnostics)
    {
        var list = new List<PropertyDefinition>(model.Properties);

        if (model.IncludeAll)
        {
            diagnostics.Info(DiagnosticCodes.IncludeAllInUse,
                "IncludeAll() exposes members implicitly; declare members explicitly once migration is complete.", model.Name);

            foreach (var member in PublicMembers(model.SourceType))
            {
                if (model.ExcludedMembers.Contains(member.Name)) continue;
                if (list.Any(p => p.SourceMember?.Name == member.Name)) continue;
                if (profile.IncludeAllExclusions.Any(exclude => exclude(model.SourceType, member))) continue;
                list.Add(new PropertyDefinition(member));
            }
        }

        // Apply placements in declaration order so later hints win over earlier ones.
        foreach (var property in model.Properties.Where(p => p.Placement.Kind != PlacementKind.Declared).ToList())
        {
            var placement = property.Placement;
            if (placement.Kind == PlacementKind.First)
            {
                list.Remove(property);
                list.Insert(0, property);
                continue;
            }

            var anchor = list.FirstOrDefault(p => !ReferenceEquals(p, property) && p.Matches(placement.Anchor!));
            if (anchor is null)
            {
                diagnostics.Error(DiagnosticCodes.PlacementAnchorNotFound,
                    $"{placement.Kind} anchor '{placement.Anchor}' is not a property of the model.", model.Name, property.Name);
                continue;
            }

            list.Remove(property);
            var index = list.IndexOf(anchor);
            list.Insert(placement.Kind == PlacementKind.After ? index + 1 : index, property);
        }

        return list;
    }

    /// <summary>Public readable instance properties (no indexers), base types first, in metadata order.</summary>
    internal static IEnumerable<PropertyInfo> PublicMembers(Type type)
    {
        var hierarchy = new List<Type>();
        for (var t = type; t is not null && t != typeof(object); t = t.BaseType) hierarchy.Insert(0, t);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<PropertyInfo>();
        foreach (var t in hierarchy)
        {
            var declared = t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
                .OrderBy(p => p.MetadataToken);
            foreach (var p in declared)
            {
                if (seen.Add(p.Name)) result.Add(p);
                else result[result.FindIndex(r => r.Name == p.Name)] = p; // 'new' hides base member: keep position, take derived
            }
        }
        return result;
    }

    private static IEnumerable<UnresolvedTypeRef> Unresolved(TypeRef type) => type switch
    {
        UnresolvedTypeRef u => [u],
        CollectionTypeRef c => Unresolved(c.Element),
        DictionaryTypeRef d => Unresolved(d.Key).Concat(Unresolved(d.Value)),
        _ => [],
    };
}

/// <summary>Default type resolution: conventions first, then built-in rules.</summary>
internal sealed class TypeResolver(ProfileDefinition profile) : ITypeResolver
{
    private static readonly Dictionary<Type, PrimitiveKind> Primitives = new()
    {
        [typeof(bool)] = PrimitiveKind.Boolean,
        [typeof(byte)] = PrimitiveKind.Byte,
        [typeof(sbyte)] = PrimitiveKind.SByte,
        [typeof(short)] = PrimitiveKind.Int16,
        [typeof(ushort)] = PrimitiveKind.UInt16,
        [typeof(int)] = PrimitiveKind.Int32,
        [typeof(uint)] = PrimitiveKind.UInt32,
        [typeof(long)] = PrimitiveKind.Int64,
        [typeof(ulong)] = PrimitiveKind.UInt64,
        [typeof(float)] = PrimitiveKind.Single,
        [typeof(double)] = PrimitiveKind.Double,
        [typeof(decimal)] = PrimitiveKind.Decimal,
        [typeof(char)] = PrimitiveKind.Char,
        [typeof(string)] = PrimitiveKind.String,
        [typeof(Guid)] = PrimitiveKind.Guid,
        [typeof(DateTime)] = PrimitiveKind.DateTime,
        [typeof(DateTimeOffset)] = PrimitiveKind.DateTimeOffset,
        [typeof(TimeSpan)] = PrimitiveKind.TimeSpan,
        [typeof(DateOnly)] = PrimitiveKind.DateOnly,
        [typeof(TimeOnly)] = PrimitiveKind.TimeOnly,
        [typeof(Uri)] = PrimitiveKind.Uri,
        [typeof(object)] = PrimitiveKind.Object,
        [typeof(byte[])] = PrimitiveKind.Binary,
    };

    public string? FindModelName(Type sourceType) => profile.FindModel(sourceType)?.Name;

    public TypeRef Resolve(Type type)
    {
        var underlying = System.Nullable.GetUnderlyingType(type);
        if (underlying is not null) return ResolveCore(underlying).WithNullable();
        return ResolveCore(type);
    }

    private TypeRef ResolveCore(Type type)
    {
        foreach (var convention in profile.TypeConventions)
        {
            var resolved = convention.Resolve(type, this);
            if (resolved is not null) return resolved;
        }

        if (FindModelName(type) is { } modelName) return new ModelTypeRef(modelName);
        if (Primitives.TryGetValue(type, out var kind)) return new PrimitiveTypeRef(kind);
        if (type.IsEnum) return new EnumTypeRef(type);

        if ((FindGenericInterface(type, typeof(IDictionary<,>)) ?? FindGenericInterface(type, typeof(IReadOnlyDictionary<,>))) is { } dictionary)
        {
            var args = dictionary.GetGenericArguments();
            return new DictionaryTypeRef(Resolve(args[0]), Resolve(args[1]));
        }

        if (type.IsArray) return new CollectionTypeRef(Resolve(type.GetElementType()!));
        if (FindGenericInterface(type, typeof(IEnumerable<>)) is { } enumerable)
            return new CollectionTypeRef(Resolve(enumerable.GetGenericArguments()[0]));

        return new UnresolvedTypeRef(type);
    }

    private static Type? FindGenericInterface(Type type, Type genericDefinition)
    {
        if (type.IsGenericType && type.GetGenericTypeDefinition() == genericDefinition) return type;
        return type.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == genericDefinition);
    }
}
