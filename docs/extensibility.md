# Extensibility

Modelwright's pipeline has a public extension point at every stage. This page shows how to write each
one; [Concepts](concepts.md) describes the pipeline itself.

| Extension point | Interface | Registered with | Runs on | Typical use |
|---|---|---|---|---|
| Model convention | `IModelConvention` | `profile.AddConvention(...)` | Definitions, before resolution | Naming rules, defaults |
| Type convention | `ITypeConvention` | `profile.AddTypeConvention(...)` | Each CLR type being resolved | Wrapper and value types |
| Validator | `IContractValidator` | `profile.AddValidator(...)` | The resolved IR | House rules |
| Annotation | `Annotate(key, value)` | Model and property builders | Carried into the IR | Metadata for your own emitter |
| Emitter | `IEmitter` | `job.Emit(emitter, directory)` | The resolved IR | New output formats |
| Serializer dialect | `ISerializerDialect` | `CSharpEmitterOptions.Dialect` | Each generated C# class | Other serializers' attributes |

Conventions, type conventions and validators are registered on the `ProfileBuilder`, so a derived
profile (`V2 : V1`) that calls `base.Configure(profile)` inherits those of its base profile. Emitters
are registered per profile on the runner.

The examples below are complete; they use this domain type:

```csharp
public readonly record struct Maybe<T>(T? Value);

public class CustomerEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public Maybe<string> Email { get; set; }
    public Maybe<int> Age { get; set; }
}
```

## Model conventions

An `IModelConvention` changes model definitions after `Configure` has run and before types are
resolved. It sees one `ModelDefinition` at a time, with its contract name, documentation, properties
(`PropertyDefinition`: name, required, nullable, type override, placement, mapping) and annotations,
and may change any of them. Conventions run in registration order.

This one drops a suffix from model names, so `CustomerEntity` becomes `Customer`:

```csharp
public sealed class TrimSuffixConvention(string suffix) : IModelConvention
{
    public void Apply(ModelDefinition model, ProfileDefinition profile, DiagnosticBag diagnostics)
    {
        if (model.Name.EndsWith(suffix, StringComparison.Ordinal) && model.Name.Length > suffix.Length)
            model.Name = model.Name[..^suffix.Length];
    }
}

profile.AddConvention(new TrimSuffixConvention("Entity"));
```

A convention overrides what the profile says: a model renamed with `Named("CustomerEntity")` is
trimmed too. Check the definition first when a convention should only fill in defaults. For a
one-off rule, `new DelegateModelConvention(model => ...)` saves the class.

## Type conventions

An `ITypeConvention` turns a CLR type into a contract type (`TypeRef`). Type conventions are consulted
in registration order before the built-in rules; the first that returns a `TypeRef` wins, and `null`
passes the type on. `MapType<TSource, TTarget>()` and `ExternalType<T>()` are type conventions too.

`ITypeResolver.Resolve` resolves another type through the whole chain, which is what generic wrappers
need. This one exposes `Maybe<T>` as a nullable `T`:

```csharp
public sealed class MaybeConvention : ITypeConvention
{
    public TypeRef? Resolve(Type type, ITypeResolver resolver) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Maybe<>)
            ? resolver.Resolve(type.GetGenericArguments()[0]).WithNullable()
            : null;
}

profile.AddTypeConvention(new MaybeConvention());
```

`Email` resolves to `String?` and `Age` to `Int32?`. A convention never receives `Nullable<T>`: the
resolver unwraps it first and marks the result nullable itself. The available contract types are
`PrimitiveTypeRef`, `ModelTypeRef`, `EnumTypeRef`, `CollectionTypeRef`, `DictionaryTypeRef`,
`ExternalTypeRef` and `NamedTypeRef` (a type known only by name, such as a hand-written class);
`ITypeResolver.FindModelName` gives the contract name of a declared model.

## Validators

An `IContractValidator` checks the resolved contract set after the built-in validators. Report
problems to the `DiagnosticBag`: an error stops generation for the profile and fails the run, a
warning or info is only reported.

```csharp
public sealed class DocumentedValidator : IContractValidator
{
    public const string MissingDocumentation = "ACME001";

    public void Validate(ContractSet contracts, DiagnosticBag diagnostics)
    {
        foreach (var model in contracts.Models)
        {
            if (model.Documentation is null)
                diagnostics.Warning(MissingDocumentation, "Model has no documentation.", model.Name);

            foreach (var property in model.Properties.Where(p => p.Documentation is null))
                diagnostics.Warning(MissingDocumentation, "Property has no documentation.", model.Name, property.Name);
        }
    }
}

profile.AddValidator(new DocumentedValidator());
```

```
warning ACME001 [CustomersV1] Customer.Email: Property has no documentation.
```

Give your own diagnostics a code with your own prefix; codes starting with `MW` belong to Modelwright
(see [Diagnostics](diagnostics.md)).

## Annotations and builder extensions

`Annotate(key, value)` on a model or property builder attaches free-form metadata that is carried into
`ContractModel.Annotations` and `ContractProperty.Annotations`. Wrap it in an extension method so a
profile reads like the rest of the builder, and add a matching reader for your emitter:

```csharp
public static class ExampleAnnotations
{
    public const string Key = "acme:example";

    public static PropertyBuilder<T> Example<T>(this PropertyBuilder<T> property, string example) =>
        property.Annotate(Key, example);

    public static string? GetExample(this ContractProperty property) =>
        property.Annotations.TryGetValue(Key, out var value) ? value as string : null;
}

m.Property(x => x.Id).Doc("Identifier.").Required().Example("42");
```

Prefix keys with a name of your own (`acme:`) so they do not collide with other extensions; the C#
emitter's `CSharpAttribute(...)` extension works the same way under `csharp:`. Annotations are not part
of the [contract snapshot](compatibility.md), so changing one is never a contract change.

## Emitters

An `IEmitter` turns a `ContractSet` into files. It returns `EmittedFile`s with a path relative to the
output directory it is registered with and never touches the file system: the runner writes the files
in write mode and compares them in verify mode.

```csharp
public sealed class FieldCatalogueEmitter : IEmitter
{
    public string Name => "FieldCatalogue";

    public IEnumerable<EmittedFile> Emit(EmitContext context)
    {
        var csv = new StringBuilder();
        csv.Append("# ").Append(context.GeneratedMarker).Append('\n');
        csv.Append("model,property,type,required,example\n");

        foreach (var model in context.Contracts.Models)
        foreach (var property in model.Properties)
        {
            csv.Append(model.Name).Append(',')
               .Append(property.Name).Append(',')
               .Append(property.Type).Append(',')
               .Append(property.IsRequired ? "yes" : "no").Append(',')
               .Append(property.GetExample()).Append('\n');
        }

        yield return new EmittedFile($"{context.Contracts.ProfileName}.fields.csv", csv.ToString());
    }
}

runner.Add(new CustomersV1(), job => job.Emit(new FieldCatalogueEmitter(), "docs/contracts"));
```

```
# Generated by Modelwright from profile 'CustomersV1'.
model,property,type,required,example
Customer,Id,Int32,yes,42
Customer,Name,String,no,Ada
Customer,Email,String?,no,
Customer,Age,Int32?,no,
```

Rules for emitters:

- **Write the marker.** Every file must contain `context.GeneratedMarker`, usually in a header comment.
  The runner uses it to recognise files the profile owns: a marked file the emitter no longer produces
  is stale (reported in verify mode, deleted in write mode); a file without the marker is never
  touched.
- **Be deterministic.** The same contract set must give the same bytes: no timestamps, machine names
  or unordered collections. `Models` and `Properties` are already in contract order, and
  `ContractSet.Enums` lists the enums in a stable order. Line endings may differ (verify ignores them).
- **Report, don't throw.** Report problems with the options or the contract to `context.Diagnostics`.
  An exception is caught and reported as `MW0012`, which tells the user less.
- **Treat the IR as read-only.** Several emitters receive the same `ContractSet`.
- Mapping emitters can reuse `MappingPlan.Forward(model)` and `MappingPlan.Reverse(model)`, which
  classify each property the way the AutoMapper and Mapster emitters do.

## Serializer dialects (C#)

The C# emitter asks its `ISerializerDialect` for the attributes of each class and property. Besides the
built-in `SerializerDialects.Newtonsoft` and `SerializerDialects.SystemTextJson`, a dialect can target
any other serializer. This one renders data contract attributes:

```csharp
public sealed class DataContractDialect : ISerializerDialect
{
    private const string Ns = "System.Runtime.Serialization";

    public IEnumerable<CSharpAttribute> GetClassAttributes(ContractModel model) =>
        [new CSharpAttribute($"DataContract(Name = \"{model.Name}\")", Ns)];

    public IEnumerable<CSharpAttribute> GetPropertyAttributes(ContractModel model, ContractProperty property) =>
        [new CSharpAttribute(
            property.IsRequired
                ? $"DataMember(Order = {property.Order}, IsRequired = true)"
                : $"DataMember(Order = {property.Order})",
            Ns)];
}

new CSharpEmitter(o => { o.Namespace = "Acme.Api.V1"; o.Dialect = new DataContractDialect(); });
```

```csharp
using System.Runtime.Serialization;

[DataContract(Name = "Customer")]
public partial class Customer
{
    [DataMember(Order = 1, IsRequired = true)]
    public int Id { get; set; }
    ...
```

`CSharpAttribute.Namespace` is added to the file's `using` directives.

## Emitter options

Before writing an emitter, check whether an option of an existing one covers the case. The delegate
options are extension points of their own:

| Emitter | Options |
|---|---|
| C# | `FileName`, `Dialect`; `CSharpAttribute(...)` on builders |
| JSON Schema | `TypeSchema` (schemas for external and named types), `PropertyName`, `EnumMemberName`, `ModelFileName` |
| TypeScript | `TypeName` (TypeScript types for external and named types), `PropertyName`, `EnumMemberName`, `TypeFileName` |
| Markdown | `TypeName`, `PropertyName` |
| AutoMapper, Mapster | `Include`, `ReverseMaps` per model; partial-method hooks in the generated code |

See the page of each emitter under [Documentation](../README.md#documentation).

## Testing extensions

Every stage can run without the runner or the file system, so extensions are easy to unit test:

```csharp
var diagnostics = new DiagnosticBag("CustomersV1");
var contracts = ContractResolver.Resolve(new CustomersV1().BuildDefinition(), diagnostics);

var customer = contracts.Models[0];
Assert.Equal("Customer", customer.Name);                          // model convention
Assert.Equal("String?", customer.Properties[2].Type.ToString());   // type convention
Assert.Contains(diagnostics.Items, d => d.Code == "ACME001");      // validator

var file = new FieldCatalogueEmitter().Emit(new EmitContext(contracts, diagnostics)).Single();
Assert.Equal(expectedCsv, file.Content);                          // emitter (golden text)
```

`ContractResolver.Resolve` applies model conventions, type conventions and all validators, exactly as
the runner does.

## Packaging an extension

Put shared extensions in a library that references only `Modelwright` (and `Modelwright.CSharp` for a
dialect). Like the profiles, it belongs in the project that runs the generator; the projects that
compile the generated files do not reference it.
