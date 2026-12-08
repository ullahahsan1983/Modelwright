using System;
using System.Collections.Generic;
using Modelwright.Metadata;

namespace Modelwright.CSharp;

/// <summary>How primitive type names are written.</summary>
public enum TypeNameStyle
{
    /// <summary>C# keywords: <c>bool</c>, <c>string</c>, <c>long</c>.</summary>
    Keyword,
    /// <summary>CLR names: <c>Boolean</c>, <c>String</c>, <c>Int64</c>.</summary>
    ClrName,
}

/// <summary>How collections are written.</summary>
public enum CollectionStyle
{
    /// <summary><c>List&lt;T&gt;</c></summary>
    List,
    /// <summary><c>IList&lt;T&gt;</c></summary>
    IList,
    /// <summary><c>IReadOnlyList&lt;T&gt;</c></summary>
    IReadOnlyList,
    /// <summary><c>T[]</c></summary>
    Array,
}

/// <summary>How <see cref="PrimitiveKind.Binary"/> is written.</summary>
public enum BinaryStyle
{
    /// <summary><c>byte[]</c></summary>
    ByteArray,
    /// <summary><c>string</c> (Base64 content).</summary>
    Base64String,
}

/// <summary>Options for <see cref="CSharpEmitter"/>.</summary>
public sealed class CSharpEmitterOptions
{
    /// <summary>Namespace of the generated types (required).</summary>
    public string Namespace { get; set; } = "";

    /// <summary>Use a file-scoped namespace (<c>namespace X;</c>). Default true.</summary>
    public bool FileScopedNamespace { get; set; } = true;

    /// <summary>Generate <c>partial</c> classes so hand-written members can live in separate files. Default true.</summary>
    public bool Partial { get; set; } = true;

    /// <summary>Generate <c>sealed</c> classes. Default false.</summary>
    public bool Sealed { get; set; }

    /// <summary>Indentation unit. Default four spaces.</summary>
    public string Indent { get; set; } = "    ";

    /// <summary>Line terminator. Default <c>\n</c> (verification ignores line-ending differences).</summary>
    public string NewLine { get; set; } = "\n";

    /// <summary>Primitive type name style. Default <see cref="TypeNameStyle.Keyword"/>.</summary>
    public TypeNameStyle TypeNameStyle { get; set; } = TypeNameStyle.Keyword;

    /// <summary>Collection style. Default <see cref="CollectionStyle.List"/>.</summary>
    public CollectionStyle CollectionStyle { get; set; } = CollectionStyle.List;

    /// <summary>Binary style. Default <see cref="BinaryStyle.ByteArray"/>.</summary>
    public BinaryStyle BinaryStyle { get; set; } = BinaryStyle.ByteArray;

    /// <summary>
    /// Emit nullable reference type annotations (<c>#nullable enable</c> and <c>?</c> on nullable references).
    /// Default false: only nullable value types get <c>?</c>.
    /// </summary>
    public bool NullableReferenceTypes { get; set; }

    /// <summary>Serializer dialect for order/required attributes. Default <see cref="SerializerDialects.None"/>.</summary>
    public ISerializerDialect Dialect { get; set; } = SerializerDialects.None;

    /// <summary>Namespaces always imported, in this order, before the computed ones.</summary>
    public IList<string> Usings { get; set; } = new List<string>();

    /// <summary>Import namespaces required by the generated code. Default true.</summary>
    public bool AutoUsings { get; set; } = true;

    /// <summary>Emit XML documentation comments. Default true.</summary>
    public bool Documentation { get; set; } = true;

    /// <summary>
    /// Header lines (without comment markers). Null uses the default <c>&lt;auto-generated&gt;</c> header.
    /// The header must contain the generated marker for stale-file detection; use <c>{marker}</c> as a placeholder.
    /// </summary>
    public IList<string>? Header { get; set; }

    /// <summary>File name for a model. Default <c>{Name}.cs</c>.</summary>
    public Func<ContractModel, string> FileName { get; set; } = m => m.Name + ".cs";
}
