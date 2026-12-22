using System.Reflection;
using Modelwright.AutoMapper;
using Modelwright.CSharp;

namespace Modelwright.Tests;

/// <summary>
/// Library assemblies may only depend on the BCL and on each other, so the packages carry no
/// dependencies of their own.
/// </summary>
public class IsolationTests
{
    public static TheoryData<string> LibraryAssemblies =>
    [
        typeof(ModelProfile).Assembly.GetName().Name!,
        typeof(CSharpEmitter).Assembly.GetName().Name!,
        typeof(AutoMapperProfileEmitter).Assembly.GetName().Name!,
        typeof(JsonSchema.JsonSchemaEmitter).Assembly.GetName().Name!,
        typeof(TypeScript.TypeScriptEmitter).Assembly.GetName().Name!,
        typeof(Markdown.MarkdownEmitter).Assembly.GetName().Name!,
        typeof(Mapster.MapsterRegisterEmitter).Assembly.GetName().Name!,
        typeof(Tool.ModelwrightTool).Assembly.GetName().Name!
    ];

    [Theory]
    [MemberData(nameof(LibraryAssemblies))]
    public void LibraryAssembly_References_OnlyBclAndModelwright(string assemblyName)
    {
        var references = Assembly.Load(assemblyName).GetReferencedAssemblies().Select(a => a.Name!).ToList();

        var foreign = references
            .Where(name => !(name.StartsWith("System", StringComparison.Ordinal)
                             || name is "netstandard" or "mscorlib" or "Microsoft.CSharp"
                             || name == "Modelwright" || name.StartsWith("Modelwright.", StringComparison.Ordinal)))
            .ToList();

        Assert.True(foreign.Count == 0, $"{assemblyName} references: {string.Join(", ", foreign)}");
    }
}
