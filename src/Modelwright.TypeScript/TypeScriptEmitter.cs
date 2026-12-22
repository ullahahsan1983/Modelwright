using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Modelwright.Emit;
using Modelwright.Metadata;

namespace Modelwright.TypeScript;

/// <summary>Emits TypeScript declarations (interfaces or type aliases, and enums) for a contract set.</summary>
public sealed class TypeScriptEmitter : IEmitter
{
    private static readonly Regex Identifier = new("^[A-Za-z_$][A-Za-z0-9_$]*$", RegexOptions.CultureInvariant);

    private readonly TypeScriptEmitterOptions _options;

    /// <summary>Creates the emitter.</summary>
    public TypeScriptEmitter(TypeScriptEmitterOptions options) => _options = options;

    /// <summary>Creates the emitter, configuring default options.</summary>
    public TypeScriptEmitter(Action<TypeScriptEmitterOptions>? configure = null) : this(Configure(configure)) { }

    /// <inheritdoc />
    public string Name => "typescript";

    /// <inheritdoc />
    public IEnumerable<EmittedFile> Emit(EmitContext context)
    {
        var contracts = context.Contracts;
        if (_options.Layout == TypeScriptLayout.SingleFile)
        {
            var file = new FileWriter(_options, context);
            foreach (var e in contracts.Enums) file.Enum(e);
            foreach (var model in contracts.Models) file.Model(model);
            yield return new EmittedFile(_options.FileName ?? contracts.ProfileName + ".ts", file.Build());
            yield break;
        }

        foreach (var e in contracts.Enums)
        {
            var file = new FileWriter(_options, context);
            file.Enum(e);
            yield return new EmittedFile(_options.TypeFileName(TypeName(e)), file.Build());
        }
        foreach (var model in contracts.Models)
        {
            var file = new FileWriter(_options, context, importsFor: model.Name);
            file.Model(model);
            yield return new EmittedFile(_options.TypeFileName(model.Name), file.Build());
        }
    }

    /// <summary>TypeScript name of an enum: its contract name with <c>.</c> replaced by <c>_</c>.</summary>
    public static string TypeName(ContractEnum e) => e.Name.Replace('.', '_');

    private static TypeScriptEmitterOptions Configure(Action<TypeScriptEmitterOptions>? configure)
    {
        var options = new TypeScriptEmitterOptions();
        configure?.Invoke(options);
        return options;
    }

    private sealed class FileWriter(TypeScriptEmitterOptions options, EmitContext context, string? importsFor = null)
    {
        private readonly StringBuilder _body = new();
        private readonly SortedSet<string> _imports = new(StringComparer.Ordinal);
        private readonly HashSet<(string, string)> _reported = [];

        public string Build()
        {
            var sb = new StringBuilder();
            var header = options.Header ??
            [
                "{marker}",
                "Do not edit: change the profile and regenerate."
            ];
            foreach (var line in header) sb.Append("// ").Append(line.Replace("{marker}", context.GeneratedMarker)).Append('\n');
            if (header.Count > 0) sb.Append('\n');

            foreach (var name in _imports)
            {
                sb.Append("import type { ").Append(name).Append(" } from './")
                  .Append(StripTs(options.TypeFileName(name))).Append(options.ImportExtension).Append("';\n");
            }
            if (_imports.Count > 0) sb.Append('\n');

            sb.Append(_body.ToString().TrimEnd('\n')).Append('\n');
            return sb.ToString();
        }

        public void Enum(ContractEnum e)
        {
            var name = TypeName(e);
            if (options.EnumStyle == TypeScriptEnumStyle.StringUnion)
            {
                var union = e.IsFlags ? "string" : string.Join(" | ", e.Members.Select(m => Quote(options.EnumMemberName(m.Name))));
                _body.Append("export type ").Append(name).Append(" = ").Append(union).Append(";\n\n");
                return;
            }

            _body.Append("export enum ").Append(name).Append(" {\n");
            foreach (var member in e.Members)
            {
                var value = options.EnumStyle == TypeScriptEnumStyle.StringEnum
                    ? Quote(options.EnumMemberName(member.Name))
                    : member.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                _body.Append(options.Indent).Append(member.Name).Append(" = ").Append(value).Append(",\n");
            }
            _body.Append("}\n\n");
        }

        public void Model(ContractModel model)
        {
            Doc("", model.Documentation, null);
            _body.Append(options.Declaration == TypeScriptDeclaration.Interface
                ? $"export interface {model.Name} {{\n"
                : $"export type {model.Name} = {{\n");

            foreach (var property in model.Properties)
            {
                Doc(options.Indent, property.Documentation, property.IsObsolete ? property.ObsoleteMessage ?? "" : null);
                var name = options.PropertyName(property.Name);
                _body.Append(options.Indent)
                     .Append(options.ReadonlyProperties ? "readonly " : "")
                     .Append(Identifier.IsMatch(name) ? name : Quote(name))
                     .Append(options.OptionalWhenNotRequired && !property.IsRequired ? "?: " : ": ")
                     .Append(Type(property.Type, model, property))
                     .Append(";\n");
            }

            _body.Append(options.Declaration == TypeScriptDeclaration.Interface ? "}\n\n" : "};\n\n");
        }

        private string Type(TypeRef type, ContractModel model, ContractProperty property)
        {
            var name = type switch
            {
                PrimitiveTypeRef p => Primitive(p.Kind),
                ModelTypeRef m => Import(m.ModelName),
                EnumTypeRef e => context.Contracts.FindEnum(e.ClrType) is { } entry ? Import(TypeName(entry)) : "unknown",
                CollectionTypeRef c => Element(Type(c.Element, model, property)) + "[]",
                DictionaryTypeRef d => $"Record<string, {Type(d.Value, model, property)}>",
                ExternalTypeRef or NamedTypeRef => Custom(type, model, property),
                _ => "unknown",
            };
            return type.IsNullable && name != "unknown" ? name + " | null" : name;
        }

        private string Custom(TypeRef type, ContractModel model, ContractProperty property)
        {
            if (options.TypeName?.Invoke(type) is { } custom) return custom;
            if (_reported.Add((model.Name, property.Name)))
            {
                context.Diagnostics.Warning(TypeScriptDiagnosticCodes.NoTypeName,
                    $"No TypeScript type for '{type}': written as unknown. Provide one with the TypeName option.",
                    model.Name, property.Name);
            }
            return "unknown";
        }

        private string Import(string name)
        {
            if (importsFor is not null && name != importsFor) _imports.Add(name);
            return name;
        }

        private static string Element(string type) => type.Contains(" | ", StringComparison.Ordinal) ? "(" + type + ")" : type;

        private static string Primitive(PrimitiveKind kind) => kind switch
        {
            PrimitiveKind.Boolean => "boolean",
            PrimitiveKind.Byte or PrimitiveKind.SByte or PrimitiveKind.Int16 or PrimitiveKind.UInt16 or PrimitiveKind.Int32
                or PrimitiveKind.UInt32 or PrimitiveKind.Int64 or PrimitiveKind.UInt64
                or PrimitiveKind.Single or PrimitiveKind.Double or PrimitiveKind.Decimal => "number",
            PrimitiveKind.Object => "unknown",
            _ => "string",
        };

        private void Doc(string indent, string? documentation, string? deprecated)
        {
            if (!options.Documentation) return;
            var lines = new List<string>();
            if (!string.IsNullOrWhiteSpace(documentation))
                lines.AddRange(documentation.Replace("\r\n", "\n").Split('\n').Select(l => l.TrimEnd()));
            if (deprecated is not null) lines.Add(deprecated.Length == 0 ? "@deprecated" : "@deprecated " + deprecated);
            if (lines.Count == 0) return;

            if (lines.Count == 1)
            {
                _body.Append(indent).Append("/** ").Append(Escape(lines[0])).Append(" */\n");
                return;
            }
            _body.Append(indent).Append("/**\n");
            foreach (var line in lines) _body.Append(indent).Append(line.Length == 0 ? " *" : " * " + Escape(line)).Append('\n');
            _body.Append(indent).Append(" */\n");
        }

        private static string Escape(string text) => text.Replace("*/", "*\\/");

        private static string Quote(string value) => "'" + value.Replace("\\", "\\\\").Replace("'", "\\'") + "'";

        private static string StripTs(string fileName) =>
            fileName.EndsWith(".ts", StringComparison.Ordinal) ? fileName[..^3] : fileName;
    }
}

/// <summary>Diagnostic codes reported by <see cref="TypeScriptEmitter"/>.</summary>
public static class TypeScriptDiagnosticCodes
{
    /// <summary>A type has no TypeScript name (external or named type without <c>TypeName</c>): written as <c>unknown</c>.</summary>
    public const string NoTypeName = "MWTS001";
}
