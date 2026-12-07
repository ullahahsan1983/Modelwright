using System.Collections.Generic;
using Modelwright.Metadata;

namespace Modelwright.CSharp;

/// <summary>An attribute to render on a generated member.</summary>
/// <param name="Text">Attribute text without brackets, e.g. <c>JsonPropertyOrder(1)</c>.</param>
/// <param name="Namespace">Namespace to import, if any.</param>
public sealed record CSharpAttribute(string Text, string? Namespace = null);

/// <summary>Renders serializer-specific attributes (order, required) for a target serializer.</summary>
public interface ISerializerDialect
{
    /// <summary>Attributes for the class.</summary>
    IEnumerable<CSharpAttribute> GetClassAttributes(ContractModel model);

    /// <summary>Attributes for a property.</summary>
    IEnumerable<CSharpAttribute> GetPropertyAttributes(ContractModel model, ContractProperty property);
}

/// <summary>Built-in dialects.</summary>
public static class SerializerDialects
{
    /// <summary>No serializer attributes.</summary>
    public static ISerializerDialect None { get; } = new NoDialect();

    /// <summary>Newtonsoft.Json: <c>[JsonProperty(Order = n, Required = Required.Always)]</c>.</summary>
    public static ISerializerDialect Newtonsoft { get; } = new NewtonsoftDialect();

    /// <summary>System.Text.Json: <c>[JsonPropertyOrder(n)]</c>, <c>[JsonRequired]</c>.</summary>
    public static ISerializerDialect SystemTextJson { get; } = new SystemTextJsonDialect();

    private sealed class NoDialect : ISerializerDialect
    {
        public IEnumerable<CSharpAttribute> GetClassAttributes(ContractModel model) => [];
        public IEnumerable<CSharpAttribute> GetPropertyAttributes(ContractModel model, ContractProperty property) => [];
    }

    private sealed class NewtonsoftDialect : ISerializerDialect
    {
        public IEnumerable<CSharpAttribute> GetClassAttributes(ContractModel model) => [];

        public IEnumerable<CSharpAttribute> GetPropertyAttributes(ContractModel model, ContractProperty property)
        {
            var text = property.IsRequired
                ? $"JsonProperty(Order = {property.Order}, Required = Required.Always)"
                : $"JsonProperty(Order = {property.Order})";
            yield return new CSharpAttribute(text, "Newtonsoft.Json");
        }
    }

    private sealed class SystemTextJsonDialect : ISerializerDialect
    {
        private const string Ns = "System.Text.Json.Serialization";

        public IEnumerable<CSharpAttribute> GetClassAttributes(ContractModel model) => [];

        public IEnumerable<CSharpAttribute> GetPropertyAttributes(ContractModel model, ContractProperty property)
        {
            yield return new CSharpAttribute($"JsonPropertyOrder({property.Order})", Ns);
            if (property.IsRequired) yield return new CSharpAttribute("JsonRequired", Ns);
        }
    }
}
