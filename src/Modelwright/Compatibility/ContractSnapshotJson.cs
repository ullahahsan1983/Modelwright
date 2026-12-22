using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Modelwright.Compatibility;

/// <summary>Reads and writes <see cref="ContractSnapshot"/> files (<c>*.contract.json</c>).</summary>
/// <remarks>
/// The layout is fixed so that diffs stay small: one line per property and per enum member, optional
/// flags only when set, <c>\n</c> line endings.
/// </remarks>
public static class ContractSnapshotJson
{
    /// <summary>Version of the file layout written by this library.</summary>
    public const int FormatVersion = 1;

    /// <summary>Serializes <paramref name="snapshot"/>; <paramref name="generatedMarker"/> is written as <c>generatedBy</c>.</summary>
    public static string Write(ContractSnapshot snapshot, string generatedMarker)
    {
        var sb = new StringBuilder();
        sb.Append("{\n");
        sb.Append("  \"generatedBy\": ").Append(Quote(generatedMarker)).Append(",\n");
        sb.Append("  \"format\": ").Append(FormatVersion).Append(",\n");
        sb.Append("  \"profile\": ").Append(Quote(snapshot.Profile)).Append(",\n");
        sb.Append("  \"policy\": ").Append(Quote(snapshot.Policy.ToString())).Append(",\n");

        sb.Append("  \"models\": ");
        WriteArray(sb, snapshot.Models, "  ", (model, indent) =>
        {
            sb.Append(indent).Append("{\n");
            sb.Append(indent).Append("  \"name\": ").Append(Quote(model.Name)).Append(",\n");
            sb.Append(indent).Append("  \"properties\": ");
            WriteArray(sb, model.Properties, indent + "  ", (p, i) =>
            {
                sb.Append(i).Append("{ \"name\": ").Append(Quote(p.Name)).Append(", \"type\": ").Append(Quote(p.Type));
                if (p.IsNullable) sb.Append(", \"nullable\": true");
                if (p.IsRequired) sb.Append(", \"required\": true");
                if (p.IsObsolete) sb.Append(", \"obsolete\": true");
                sb.Append(" }");
            });
            sb.Append('\n').Append(indent).Append('}');
        });
        sb.Append(",\n");

        sb.Append("  \"enums\": ");
        WriteArray(sb, snapshot.Enums, "  ", (e, indent) =>
        {
            sb.Append(indent).Append("{\n");
            sb.Append(indent).Append("  \"name\": ").Append(Quote(e.Name)).Append(",\n");
            sb.Append(indent).Append("  \"members\": ");
            WriteArray(sb, e.Members, indent + "  ", (m, i) =>
                sb.Append(i).Append("{ \"name\": ").Append(Quote(m.Name)).Append(", \"value\": ").Append(m.Value).Append(" }"));
            sb.Append('\n').Append(indent).Append('}');
        });
        sb.Append("\n}\n");
        return sb.ToString();
    }

    /// <summary>Parses a snapshot file. Throws <see cref="FormatException"/> when the content is not a snapshot.</summary>
    public static ContractSnapshot Read(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            var format = root.GetProperty("format").GetInt32();
            if (format > FormatVersion)
                throw new FormatException($"Snapshot format {format} was written by a newer Modelwright (this version reads up to {FormatVersion}).");

            var policyText = root.GetProperty("policy").GetString();
            if (!Enum.TryParse<CompatibilityPolicy>(policyText, ignoreCase: false, out var policy))
                throw new FormatException($"Unknown policy '{policyText}'.");

            var models = root.GetProperty("models").EnumerateArray()
                .Select(m => new SnapshotModel(
                    RequiredString(m, "name"),
                    m.GetProperty("properties").EnumerateArray()
                        .Select(p => new SnapshotProperty(
                            RequiredString(p, "name"), RequiredString(p, "type"),
                            Flag(p, "nullable"), Flag(p, "required"), Flag(p, "obsolete")))
                        .ToList()))
                .ToList();

            var enums = root.TryGetProperty("enums", out var enumArray)
                ? enumArray.EnumerateArray()
                    .Select(e => new SnapshotEnum(
                        RequiredString(e, "name"),
                        e.GetProperty("members").EnumerateArray()
                            .Select(m => new SnapshotEnumMember(RequiredString(m, "name"), m.GetProperty("value").GetInt64()))
                            .ToList()))
                    .ToList()
                : [];

            return new ContractSnapshot(RequiredString(root, "profile"), policy, models, enums);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new FormatException(ex.Message, ex);
        }
    }

    private static void WriteArray<T>(StringBuilder sb, IReadOnlyList<T> items, string indent, Action<T, string> writeItem)
    {
        if (items.Count == 0)
        {
            sb.Append("[]");
            return;
        }

        sb.Append("[\n");
        for (var i = 0; i < items.Count; i++)
        {
            writeItem(items[i], indent + "  ");
            sb.Append(i < items.Count - 1 ? ",\n" : "\n");
        }
        sb.Append(indent).Append(']');
    }

    private static string Quote(string value) =>
        "\"" + JsonEncodedText.Encode(value, JavaScriptEncoder.UnsafeRelaxedJsonEscaping) + "\"";

    private static string RequiredString(JsonElement element, string name) =>
        element.GetProperty(name).GetString() ?? throw new FormatException($"'{name}' must not be null.");

    private static bool Flag(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.GetBoolean();
}
