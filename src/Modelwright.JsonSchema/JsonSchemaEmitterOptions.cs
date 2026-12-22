using System;
using System.Text.Json.Nodes;
using Modelwright.Metadata;

namespace Modelwright.JsonSchema;

/// <summary>How the schemas of a contract set are split into files.</summary>
public enum SchemaLayout
{
    /// <summary>One file with every model and enum under <c>$defs</c>.</summary>
    Bundled,
    /// <summary>One file per model; models refer to each other by relative file name, enums are inlined.</summary>
    FilePerModel,
}

/// <summary>How enum values are written.</summary>
public enum EnumStyle
{
    /// <summary>Numeric values (the default of System.Text.Json and Newtonsoft.Json).</summary>
    Integer,
    /// <summary>Member names (with a string enum converter).</summary>
    String,
}

/// <summary>Options for <see cref="JsonSchemaEmitter"/>.</summary>
public sealed class JsonSchemaEmitterOptions
{
    /// <summary>File layout. Default <see cref="SchemaLayout.Bundled"/>.</summary>
    public SchemaLayout Layout { get; set; } = SchemaLayout.Bundled;

    /// <summary>Bundled layout: file name. Null uses <c>{Profile}.schema.json</c>.</summary>
    public string? FileName { get; set; }

    /// <summary>File-per-model layout: file name of a model. Default <c>{Name}.schema.json</c>.</summary>
    public Func<ContractModel, string> ModelFileName { get; set; } = m => m.Name + ".schema.json";

    /// <summary>Bundled layout: model the root schema validates (<c>$ref</c> to its definition). Null validates nothing at the root.</summary>
    public string? RootModel { get; set; }

    /// <summary>When set, each file gets <c>$id</c> = base URI + file name (e.g. <c>https://example.com/schemas/</c>).</summary>
    public string? BaseUri { get; set; }

    /// <summary>JSON name of a property from its contract name. Default: unchanged (e.g. <c>JsonNamingPolicy.CamelCase.ConvertName</c>).</summary>
    public Func<string, string> PropertyName { get; set; } = name => name;

    /// <summary>Enum representation. Default <see cref="EnumStyle.Integer"/>.</summary>
    public EnumStyle EnumStyle { get; set; } = EnumStyle.Integer;

    /// <summary>JSON name of an enum member when <see cref="EnumStyle"/> is <see cref="EnumStyle.String"/>. Default: unchanged.</summary>
    public Func<string, string> EnumMemberName { get; set; } = name => name;

    /// <summary>Write <c>"additionalProperties": false</c> on models. Default false (models stay open).</summary>
    public bool ClosedModels { get; set; }

    /// <summary>Write <c>description</c> from documentation. Default true.</summary>
    public bool Documentation { get; set; } = true;

    /// <summary>
    /// Schema for a type the emitter cannot describe (<see cref="ExternalTypeRef"/>, <see cref="NamedTypeRef"/>),
    /// or null to accept any value (reported as <c>MWJS001</c>). The returned object is copied.
    /// </summary>
    public Func<TypeRef, JsonObject?>? TypeSchema { get; set; }
}
