using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Modelwright.Emit;
using Modelwright.Metadata;

namespace Modelwright.Markdown;

/// <summary>Options for <see cref="MarkdownEmitter"/>.</summary>
public sealed class MarkdownEmitterOptions
{
    /// <summary>File name. Null uses <c>{Profile}.md</c>.</summary>
    public string? FileName { get; set; }

    /// <summary>Document title. Null uses the profile name.</summary>
    public string? Title { get; set; }

    /// <summary>Text below the title, e.g. how to read the reference.</summary>
    public string? Introduction { get; set; }

    /// <summary>JSON name of a property from its contract name. Default: unchanged (e.g. <c>JsonNamingPolicy.CamelCase.ConvertName</c>).</summary>
    public Func<string, string> PropertyName { get; set; } = name => name;

    /// <summary>Type text for external and named types. Null writes their name.</summary>
    public Func<TypeRef, string?>? TypeName { get; set; }

    /// <summary>Write the list of models and enums below the title. Default true.</summary>
    public bool Contents { get; set; } = true;
}

/// <summary>Emits a Markdown reference of the contract: one table per model, one per enum.</summary>
public sealed class MarkdownEmitter : IEmitter
{
    private readonly MarkdownEmitterOptions _options;

    /// <summary>Creates the emitter.</summary>
    public MarkdownEmitter(MarkdownEmitterOptions options) => _options = options;

    /// <summary>Creates the emitter, configuring default options.</summary>
    public MarkdownEmitter(Action<MarkdownEmitterOptions>? configure = null) : this(Configure(configure)) { }

    /// <inheritdoc />
    public string Name => "markdown";

    /// <inheritdoc />
    public IEnumerable<EmittedFile> Emit(EmitContext context)
    {
        var contracts = context.Contracts;
        var sb = new StringBuilder();
        sb.Append("<!-- ").Append(context.GeneratedMarker).Append(" Do not edit: change the profile and regenerate. -->\n\n");
        sb.Append("# ").Append(_options.Title ?? contracts.ProfileName).Append("\n\n");
        if (!string.IsNullOrWhiteSpace(_options.Introduction))
            sb.Append(_options.Introduction!.Replace("\r\n", "\n").Trim()).Append("\n\n");

        if (_options.Contents)
        {
            sb.Append("Models: ").Append(string.Join(", ", contracts.Models.Select(m => Link(m.Name)))).Append("\n\n");
            if (contracts.Enums.Count > 0)
                sb.Append("Enums: ").Append(string.Join(", ", contracts.Enums.Select(e => Link(e.Name)))).Append("\n\n");
        }

        foreach (var model in contracts.Models)
        {
            sb.Append("## ").Append(model.Name).Append("\n\n");
            if (!string.IsNullOrWhiteSpace(model.Documentation))
                sb.Append(model.Documentation.Replace("\r\n", "\n").Trim()).Append("\n\n");

            if (model.Properties.Count == 0)
            {
                sb.Append("No properties.\n\n");
                continue;
            }

            sb.Append("| # | Property | Type | Required | Description |\n");
            sb.Append("|---|---|---|---|---|\n");
            foreach (var property in model.Properties)
            {
                var description = new List<string>();
                if (property.IsObsolete)
                    description.Add("**Obsolete.**" + (property.ObsoleteMessage is null ? "" : " " + Cell(property.ObsoleteMessage)));
                if (!string.IsNullOrWhiteSpace(property.Documentation)) description.Add(Cell(property.Documentation));

                sb.Append("| ").Append(property.Order)
                  .Append(" | `").Append(_options.PropertyName(property.Name)).Append('`')
                  .Append(" | ").Append(Type(property.Type, context.Contracts))
                  .Append(" | ").Append(property.IsRequired ? "yes" : "")
                  .Append(" | ").Append(string.Join(" ", description))
                  .Append(" |\n");
            }
            sb.Append('\n');
        }

        if (contracts.Enums.Count > 0)
        {
            sb.Append("## Enums\n\n");
            foreach (var e in contracts.Enums)
            {
                sb.Append("### ").Append(e.Name).Append("\n\n");
                if (e.IsFlags) sb.Append("Flags: values can be combined.\n\n");
                sb.Append("| Name | Value |\n|---|---|\n");
                foreach (var member in e.Members)
                    sb.Append("| `").Append(member.Name).Append("` | ").Append(member.Value).Append(" |\n");
                sb.Append('\n');
            }
        }

        yield return new EmittedFile(_options.FileName ?? contracts.ProfileName + ".md", sb.ToString().TrimEnd('\n') + "\n");
    }

    private string Type(TypeRef type, ContractSet contracts)
    {
        var text = type switch
        {
            PrimitiveTypeRef p => Primitive(p.Kind),
            ModelTypeRef m => Link(m.ModelName),
            EnumTypeRef e => contracts.FindEnum(e.ClrType) is { } entry ? Link(entry.Name) : e.ClrType.Name,
            CollectionTypeRef c => "array of " + Type(c.Element, contracts),
            DictionaryTypeRef d => $"map of {Type(d.Key, contracts)} to {Type(d.Value, contracts)}",
            ExternalTypeRef x => _options.TypeName?.Invoke(type) ?? x.ClrType.Name,
            NamedTypeRef n => _options.TypeName?.Invoke(type) ?? n.Name,
            _ => type.ToString(),
        };
        return type.IsNullable ? text + " (nullable)" : text;
    }

    private static string Primitive(PrimitiveKind kind) => kind switch
    {
        PrimitiveKind.Boolean => "boolean",
        PrimitiveKind.Byte => "uint8",
        PrimitiveKind.SByte => "int8",
        PrimitiveKind.Int16 => "int16",
        PrimitiveKind.UInt16 => "uint16",
        PrimitiveKind.Int32 => "int32",
        PrimitiveKind.UInt32 => "uint32",
        PrimitiveKind.Int64 => "int64",
        PrimitiveKind.UInt64 => "uint64",
        PrimitiveKind.Single => "float",
        PrimitiveKind.Double => "double",
        PrimitiveKind.Decimal => "decimal",
        PrimitiveKind.Char => "char",
        PrimitiveKind.Guid => "uuid",
        PrimitiveKind.DateTime or PrimitiveKind.DateTimeOffset => "date-time",
        PrimitiveKind.DateOnly => "date",
        PrimitiveKind.TimeOnly => "time",
        PrimitiveKind.TimeSpan => "duration",
        PrimitiveKind.Uri => "uri",
        PrimitiveKind.Binary => "base64",
        PrimitiveKind.Object => "any",
        _ => "string",
    };

    // GitHub heading anchors: lower case, without punctuation.
    private static string Link(string name) =>
        $"[{name}](#{new string(name.ToLowerInvariant().Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray())})";

    private static string Cell(string text) => text.Replace("\r\n", "\n").Trim().Replace("|", "\\|").Replace("\n", "<br>");

    private static MarkdownEmitterOptions Configure(Action<MarkdownEmitterOptions>? configure)
    {
        var options = new MarkdownEmitterOptions();
        configure?.Invoke(options);
        return options;
    }
}
