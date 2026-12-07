using System;
using Modelwright.Definitions;
using Modelwright.Diagnostics;
using Modelwright.Metadata;

namespace Modelwright.Conventions;

/// <summary>Modifies model definitions before they are resolved (e.g. naming rules).</summary>
public interface IModelConvention
{
    /// <summary>Applies the convention to <paramref name="model"/>.</summary>
    void Apply(ModelDefinition model, ProfileDefinition profile, DiagnosticBag diagnostics);
}

/// <summary>Resolves CLR types to contract types. Consulted before the built-in rules.</summary>
public interface ITypeConvention
{
    /// <summary>
    /// Returns the contract type for <paramref name="type"/> (never a <see cref="Nullable{T}"/>;
    /// nullability is applied by the resolver), or null to let the next rule decide.
    /// </summary>
    TypeRef? Resolve(Type type, ITypeResolver resolver);
}

/// <summary>Type resolution services available to type conventions.</summary>
public interface ITypeResolver
{
    /// <summary>Resolves a CLR type through the full rule chain (use for element/argument types).</summary>
    TypeRef Resolve(Type type);

    /// <summary>Contract model name configured for <paramref name="sourceType"/>, if any.</summary>
    string? FindModelName(Type sourceType);
}

/// <summary>Maps one CLR type to a contract type.</summary>
public sealed class TypeMappingConvention : ITypeConvention
{
    private readonly Type _source;
    private readonly Func<ITypeResolver, TypeRef> _map;

    /// <summary>Maps <paramref name="source"/> using <paramref name="map"/>.</summary>
    public TypeMappingConvention(Type source, Func<ITypeResolver, TypeRef> map)
    {
        _source = source;
        _map = map;
    }

    /// <inheritdoc />
    public TypeRef? Resolve(Type type, ITypeResolver resolver) => type == _source ? _map(resolver) : null;
}

/// <summary>Model convention defined by a delegate.</summary>
public sealed class DelegateModelConvention : IModelConvention
{
    private readonly Action<ModelDefinition> _apply;

    /// <summary>Creates the convention.</summary>
    public DelegateModelConvention(Action<ModelDefinition> apply) => _apply = apply;

    /// <inheritdoc />
    public void Apply(ModelDefinition model, ProfileDefinition profile, DiagnosticBag diagnostics) => _apply(model);
}
