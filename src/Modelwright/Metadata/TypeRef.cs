using System;

namespace Modelwright.Metadata;

/// <summary>Serializer-neutral primitive kinds.</summary>
public enum PrimitiveKind
{
#pragma warning disable CS1591 // self-describing
    Boolean, Byte, SByte, Int16, UInt16, Int32, UInt32, Int64, UInt64,
    Single, Double, Decimal, Char, String, Guid,
    DateTime, DateTimeOffset, TimeSpan, DateOnly, TimeOnly, Uri, Object,
#pragma warning restore CS1591
    /// <summary>Binary content (<c>byte[]</c>); usually transported as a Base64 string.</summary>
    Binary,
}

/// <summary>
/// The type of a contract property, independent of any output language.
/// Emitters translate type references into their own type syntax.
/// </summary>
public abstract record TypeRef
{
    /// <summary>Whether the value may be null.</summary>
    public bool IsNullable { get; init; }

    /// <summary>Returns a copy with <see cref="IsNullable"/> set.</summary>
    public TypeRef WithNullable(bool nullable = true) => this with { IsNullable = nullable };

    /// <summary>A type known only by name (see <see cref="NamedTypeRef"/>).</summary>
    public static NamedTypeRef Named(string name, string? @namespace = null, bool isValueType = false) =>
        new(name, @namespace, isValueType);
}

/// <summary>A primitive value.</summary>
public sealed record PrimitiveTypeRef(PrimitiveKind Kind) : TypeRef
{
    /// <summary>True for primitives represented by value types.</summary>
    public bool IsValueType => Kind is not (PrimitiveKind.String or PrimitiveKind.Uri or PrimitiveKind.Object or PrimitiveKind.Binary);

    /// <inheritdoc />
    public override string ToString() => Kind + (IsNullable ? "?" : "");
}

/// <summary>A reference to another contract model in the same contract set.</summary>
public sealed record ModelTypeRef(string ModelName) : TypeRef
{
    /// <inheritdoc />
    public override string ToString() => ModelName + (IsNullable ? "?" : "");
}

/// <summary>An enum type that is used as-is by the contract.</summary>
public sealed record EnumTypeRef(Type ClrType) : TypeRef
{
    /// <inheritdoc />
    public override string ToString() => ClrType.Name + (IsNullable ? "?" : "");
}

/// <summary>A type outside the contract set that the contract uses as-is.</summary>
public sealed record ExternalTypeRef(Type ClrType) : TypeRef
{
    /// <inheritdoc />
    public override string ToString() => ClrType.Name + (IsNullable ? "?" : "");
}

/// <summary>An ordered collection.</summary>
public sealed record CollectionTypeRef(TypeRef Element) : TypeRef
{
    /// <inheritdoc />
    public override string ToString() => $"[{Element}]" + (IsNullable ? "?" : "");
}

/// <summary>A key/value map.</summary>
public sealed record DictionaryTypeRef(TypeRef Key, TypeRef Value) : TypeRef
{
    /// <inheritdoc />
    public override string ToString() => $"{{{Key}: {Value}}}" + (IsNullable ? "?" : "");
}

/// <summary>Placeholder for a type that could not be resolved (an error has been reported).</summary>
public sealed record UnresolvedTypeRef(Type ClrType) : TypeRef
{
    /// <inheritdoc />
    public override string ToString() => "?" + ClrType.Name;
}

/// <summary>
/// A type known only by name, defined outside the contract set and outside the source assemblies
/// (for example a hand-written class that lives next to the generated ones).
/// </summary>
/// <param name="Name">Type name as written in output.</param>
/// <param name="Namespace">Namespace to import, if any.</param>
/// <param name="IsValueType">Whether the type is a value type (affects nullable rendering).</param>
public sealed record NamedTypeRef(string Name, string? Namespace = null, bool IsValueType = false) : TypeRef
{
    /// <inheritdoc />
    public override string ToString() => Name + (IsNullable ? "?" : "");
}
