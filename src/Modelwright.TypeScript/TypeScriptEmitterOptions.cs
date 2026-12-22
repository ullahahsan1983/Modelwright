using System;
using System.Collections.Generic;
using Modelwright.Metadata;

namespace Modelwright.TypeScript;

/// <summary>How declarations are split into files.</summary>
public enum TypeScriptLayout
{
    /// <summary>One file with every enum and model.</summary>
    SingleFile,
    /// <summary>One file per model and per enum, with <c>import type</c> between them.</summary>
    FilePerType,
}

/// <summary>How enums are declared.</summary>
public enum TypeScriptEnumStyle
{
    /// <summary><c>export enum Status { Open = 0 }</c>: numeric values, the default of the .NET serializers.</summary>
    NumericEnum,
    /// <summary><c>export enum Status { Open = 'Open' }</c>: names, with a string enum converter.</summary>
    StringEnum,
    /// <summary><c>export type Status = 'Open' | 'Closed';</c>: names, without runtime code.</summary>
    StringUnion,
}

/// <summary>How models are declared.</summary>
public enum TypeScriptDeclaration
{
    /// <summary><c>export interface Order { ... }</c></summary>
    Interface,
    /// <summary><c>export type Order = { ... };</c></summary>
    TypeAlias,
}

/// <summary>Options for <see cref="TypeScriptEmitter"/>.</summary>
public sealed class TypeScriptEmitterOptions
{
    /// <summary>File layout. Default <see cref="TypeScriptLayout.SingleFile"/>.</summary>
    public TypeScriptLayout Layout { get; set; } = TypeScriptLayout.SingleFile;

    /// <summary>Single-file layout: file name. Null uses <c>{Profile}.ts</c>.</summary>
    public string? FileName { get; set; }

    /// <summary>File-per-type layout: file name of a model or enum by its TypeScript name. Default <c>{Name}.ts</c>.</summary>
    public Func<string, string> TypeFileName { get; set; } = name => name + ".ts";

    /// <summary>File-per-type layout: extension used in import paths, e.g. <c>.js</c> for ES modules. Default none.</summary>
    public string ImportExtension { get; set; } = "";

    /// <summary>Model declaration style. Default <see cref="TypeScriptDeclaration.Interface"/>.</summary>
    public TypeScriptDeclaration Declaration { get; set; } = TypeScriptDeclaration.Interface;

    /// <summary>Enum declaration style. Default <see cref="TypeScriptEnumStyle.NumericEnum"/>.</summary>
    public TypeScriptEnumStyle EnumStyle { get; set; } = TypeScriptEnumStyle.NumericEnum;

    /// <summary>JSON name of a property from its contract name. Default: unchanged (e.g. <c>JsonNamingPolicy.CamelCase.ConvertName</c>).</summary>
    public Func<string, string> PropertyName { get; set; } = name => name;

    /// <summary>JSON value of an enum member for the string enum styles. Default: unchanged.</summary>
    public Func<string, string> EnumMemberName { get; set; } = name => name;

    /// <summary>Mark properties that are not <c>Required</c> optional (<c>name?:</c>). Default true.</summary>
    public bool OptionalWhenNotRequired { get; set; } = true;

    /// <summary>Declare properties <c>readonly</c>. Default false.</summary>
    public bool ReadonlyProperties { get; set; }

    /// <summary>
    /// TypeScript type for a type the emitter cannot describe (<see cref="ExternalTypeRef"/>, <see cref="NamedTypeRef"/>),
    /// or null for <c>unknown</c> (reported as <c>MWTS001</c>).
    /// </summary>
    public Func<TypeRef, string?>? TypeName { get; set; }

    /// <summary>Write JSDoc comments from documentation and obsolete markers. Default true.</summary>
    public bool Documentation { get; set; } = true;

    /// <summary>Indentation unit. Default two spaces.</summary>
    public string Indent { get; set; } = "  ";

    /// <summary>
    /// Header lines (without comment markers). Null uses a default header with the generated marker, which
    /// stale-file detection needs; use <c>{marker}</c> as a placeholder.
    /// </summary>
    public IList<string>? Header { get; set; }
}
