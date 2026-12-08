using System.Collections.Generic;
using System.Linq;

namespace Modelwright.CSharp;

/// <summary>Annotation keys and builder extensions understood by <see cref="CSharpEmitter"/>.</summary>
public static class CSharpAnnotations
{
    /// <summary>Annotation key holding a <c>List&lt;CSharpAttribute&gt;</c> of extra attributes.</summary>
    public const string Attributes = "csharp:attributes";

    /// <summary>Adds an attribute to the generated class, e.g. <c>.CSharpAttribute("DataContract", "System.Runtime.Serialization")</c>.</summary>
    public static ModelBuilder<T> CSharpAttribute<T>(this ModelBuilder<T> model, string text, string? @namespace = null)
    {
        Add(model.Definition.Annotations, new CSharpAttribute(text, @namespace));
        return model;
    }

    /// <summary>Adds an attribute to the generated property.</summary>
    public static PropertyBuilder<T> CSharpAttribute<T>(this PropertyBuilder<T> property, string text, string? @namespace = null)
    {
        Add(property.Definition.Annotations, new CSharpAttribute(text, @namespace));
        return property;
    }

    internal static IEnumerable<CSharpAttribute> GetAttributes(IReadOnlyDictionary<string, object?> annotations) =>
        annotations.TryGetValue(Attributes, out var value) && value is IEnumerable<CSharpAttribute> list
            ? list.ToList()
            : Enumerable.Empty<CSharpAttribute>();

    private static void Add(IDictionary<string, object?> annotations, CSharpAttribute attribute)
    {
        if (!annotations.TryGetValue(Attributes, out var value) || value is not List<CSharpAttribute> list)
        {
            list = [];
            annotations[Attributes] = list;
        }
        list.Add(attribute);
    }
}

/// <summary>Diagnostic codes reported by <see cref="CSharpEmitter"/>.</summary>
public static class CSharpDiagnosticCodes
{
    /// <summary>A property has the same name as its class (CS0542).</summary>
    public const string MemberNameEqualsTypeName = "MWCS001";
}
