using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Modelwright.Emit;
using Modelwright.Metadata;

namespace Modelwright.JsonSchema;

/// <summary>Emits JSON Schema (draft 2020-12) for the models of a contract set.</summary>
public sealed class JsonSchemaEmitter : IEmitter
{
    /// <summary>The <c>$schema</c> URI written to every file.</summary>
    public const string Draft202012 = "https://json-schema.org/draft/2020-12/schema";

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly JsonSchemaEmitterOptions _options;

    /// <summary>Creates the emitter.</summary>
    public JsonSchemaEmitter(JsonSchemaEmitterOptions options) => _options = options;

    /// <summary>Creates the emitter, configuring default options.</summary>
    public JsonSchemaEmitter(Action<JsonSchemaEmitterOptions>? configure = null) : this(Configure(configure)) { }

    /// <inheritdoc />
    public string Name => "jsonschema";

    /// <inheritdoc />
    public IEnumerable<EmittedFile> Emit(EmitContext context)
    {
        var writer = new SchemaWriter(_options, context);
        return _options.Layout == SchemaLayout.FilePerModel
            ? context.Contracts.Models.Select(m => File(_options.ModelFileName(m), writer.ModelFile(m, _options.ModelFileName(m))))
            : [File(BundleName(context), writer.Bundle(BundleName(context)))];
    }

    private string BundleName(EmitContext context) => _options.FileName ?? context.Contracts.ProfileName + ".schema.json";

    private static EmittedFile File(string name, JsonObject schema) =>
        new(name, schema.ToJsonString(WriteOptions).Replace("\r\n", "\n") + "\n");

    private static JsonSchemaEmitterOptions Configure(Action<JsonSchemaEmitterOptions>? configure)
    {
        var options = new JsonSchemaEmitterOptions();
        configure?.Invoke(options);
        return options;
    }

    private sealed class SchemaWriter(JsonSchemaEmitterOptions options, EmitContext context)
    {
        private readonly HashSet<(string Model, string Property, Type Type)> _reported = [];

        public JsonObject Bundle(string fileName)
        {
            var root = Header(fileName, context.Contracts.ProfileName);
            if (options.RootModel is { } rootModel)
            {
                if (context.Contracts.FindModel(rootModel) is null)
                {
                    context.Diagnostics.Error(JsonSchemaDiagnosticCodes.RootModelNotFound,
                        $"RootModel '{rootModel}' is not a model of the profile.");
                }
                root["$ref"] = "#/$defs/" + rootModel;
            }

            var defs = new JsonObject();
            foreach (var model in context.Contracts.Models)
                defs[model.Name] = Model(model, bundled: true);
            foreach (var e in context.Contracts.Enums)
                defs[e.Name] = Enum(e);
            root["$defs"] = defs;
            return root;
        }

        public JsonObject ModelFile(ContractModel model, string fileName)
        {
            var root = Header(fileName, model.Name);
            foreach (var (key, value) in Model(model, bundled: false).ToList())
                root[key] = value?.DeepClone();
            return root;
        }

        private JsonObject Header(string fileName, string title)
        {
            var root = new JsonObject { ["$schema"] = Draft202012 };
            if (options.BaseUri is { } baseUri) root["$id"] = baseUri + fileName;
            root["$comment"] = context.GeneratedMarker;
            root["title"] = title;
            return root;
        }

        private JsonObject Model(ContractModel model, bool bundled)
        {
            var schema = new JsonObject();
            Describe(schema, model.Documentation);
            schema["type"] = "object";

            var properties = new JsonObject();
            foreach (var property in model.Properties)
            {
                var propertySchema = Type(property.Type, model, property, bundled);
                Describe(propertySchema, property.Documentation);
                if (property.IsObsolete) propertySchema["deprecated"] = true;
                properties[options.PropertyName(property.Name)] = propertySchema;
            }
            schema["properties"] = properties;

            var required = model.Properties.Where(p => p.IsRequired).Select(p => (JsonNode?)options.PropertyName(p.Name)).ToArray();
            if (required.Length > 0) schema["required"] = new JsonArray(required);
            if (options.ClosedModels) schema["additionalProperties"] = false;
            return schema;
        }

        private JsonObject Enum(ContractEnum e)
        {
            var schema = new JsonObject();
            if (options.EnumStyle == EnumStyle.String)
            {
                schema["type"] = "string";
                if (!e.IsFlags)
                    schema["enum"] = new JsonArray(e.Members.Select(m => (JsonNode?)options.EnumMemberName(m.Name)).ToArray());
            }
            else
            {
                schema["type"] = "integer";
                if (!e.IsFlags)
                    schema["enum"] = new JsonArray(e.Members.Select(m => m.Value).Distinct().Select(v => (JsonNode?)v).ToArray());
            }
            return schema;
        }

        private JsonObject Type(TypeRef type, ContractModel model, ContractProperty property, bool bundled)
        {
            var schema = type switch
            {
                PrimitiveTypeRef p => Primitive(p.Kind),
                ModelTypeRef m => new JsonObject
                {
                    ["$ref"] = bundled ? "#/$defs/" + m.ModelName : ModelFileName(m.ModelName),
                },
                EnumTypeRef e => EnumReference(e, bundled),
                CollectionTypeRef c => new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = Type(c.Element, model, property, bundled),
                },
                DictionaryTypeRef d => new JsonObject
                {
                    ["type"] = "object",
                    ["additionalProperties"] = Type(d.Value, model, property, bundled),
                },
                ExternalTypeRef x => Custom(type, x.ClrType, model, property),
                NamedTypeRef => Custom(type, typeof(object), model, property),
                _ => new JsonObject(),
            };
            return type.IsNullable ? Nullable(schema) : schema;
        }

        private JsonObject EnumReference(EnumTypeRef e, bool bundled)
        {
            var entry = context.Contracts.FindEnum(e.ClrType);
            if (entry is null) return new JsonObject();
            return bundled ? new JsonObject { ["$ref"] = "#/$defs/" + entry.Name } : Enum(entry);
        }

        private string ModelFileName(string modelName) =>
            context.Contracts.FindModel(modelName) is { } target ? options.ModelFileName(target) : modelName + ".schema.json";

        private JsonObject Custom(TypeRef type, Type clrType, ContractModel model, ContractProperty property)
        {
            if (options.TypeSchema?.Invoke(type) is { } custom) return (JsonObject)custom.DeepClone();
            if (_reported.Add((model.Name, property.Name, clrType)))
            {
                context.Diagnostics.Warning(JsonSchemaDiagnosticCodes.NoTypeSchema,
                    $"No schema for type '{type}': any value is accepted. Provide one with the TypeSchema option.",
                    model.Name, property.Name);
            }
            return new JsonObject();
        }

        // A nullable simple type widens "type"; anything else becomes anyOf [schema, null].
        private static JsonObject Nullable(JsonObject schema)
        {
            if (schema.Count == 0) return schema;
            if (schema["type"] is JsonValue type && type.TryGetValue<string>(out var name) && !schema.ContainsKey("enum"))
            {
                schema["type"] = new JsonArray(name, "null");
                return schema;
            }
            return new JsonObject { ["anyOf"] = new JsonArray(schema, new JsonObject { ["type"] = "null" }) };
        }

        private static JsonObject Primitive(PrimitiveKind kind) => kind switch
        {
            PrimitiveKind.Boolean => Simple("boolean"),
            PrimitiveKind.Byte or PrimitiveKind.SByte or PrimitiveKind.Int16 or PrimitiveKind.UInt16 or PrimitiveKind.Int32
                or PrimitiveKind.UInt32 or PrimitiveKind.Int64 or PrimitiveKind.UInt64 => Simple("integer"),
            PrimitiveKind.Single or PrimitiveKind.Double or PrimitiveKind.Decimal => Simple("number"),
            PrimitiveKind.Char => new JsonObject { ["type"] = "string", ["minLength"] = 1, ["maxLength"] = 1 },
            PrimitiveKind.Guid => Simple("string", "uuid"),
            PrimitiveKind.DateTime or PrimitiveKind.DateTimeOffset => Simple("string", "date-time"),
            PrimitiveKind.DateOnly => Simple("string", "date"),
            PrimitiveKind.TimeOnly => Simple("string", "time"),
            PrimitiveKind.Uri => Simple("string", "uri"),
            PrimitiveKind.Binary => new JsonObject { ["type"] = "string", ["contentEncoding"] = "base64" },
            PrimitiveKind.Object => new JsonObject(),
            _ => Simple("string"),
        };

        private static JsonObject Simple(string type, string? format = null)
        {
            var schema = new JsonObject { ["type"] = type };
            if (format is not null) schema["format"] = format;
            return schema;
        }

        private void Describe(JsonObject schema, string? documentation)
        {
            if (options.Documentation && !string.IsNullOrWhiteSpace(documentation))
                schema["description"] = documentation.Replace("\r\n", "\n");
        }
    }
}

/// <summary>Diagnostic codes reported by <see cref="JsonSchemaEmitter"/>.</summary>
public static class JsonSchemaDiagnosticCodes
{
    /// <summary>A type has no schema (external or named type without <c>TypeSchema</c>): any value is accepted.</summary>
    public const string NoTypeSchema = "MWJS001";

    /// <summary><c>RootModel</c> is not a model of the profile.</summary>
    public const string RootModelNotFound = "MWJS002";
}
