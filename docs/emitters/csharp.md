# C# emitter (`Modelwright.CSharp`)

Emits one class per model, named `{Model}.cs`.

```csharp
new CSharpEmitter(o =>
{
    o.Namespace = "Acme.Api.V2";                    // required
    o.Dialect = SerializerDialects.Newtonsoft;      // or SystemTextJson / None
});
```

## Options

| Option | Default | Notes |
|---|---|---|
| `Namespace` | — | Required |
| `FileScopedNamespace` | `true` | `false` writes a block namespace |
| `Partial` | `true` | Lets hand-written members live in a separate file |
| `Sealed` | `false` | |
| `Indent` | four spaces | e.g. `"\t"` |
| `NewLine` | `"\n"` | Verification ignores line-ending differences |
| `TypeNameStyle` | `Keyword` | `ClrName` writes `String`, `Int64`, `Boolean` |
| `CollectionStyle` | `List` | `IList`, `IReadOnlyList`, `Array` |
| `BinaryStyle` | `ByteArray` | `Base64String` writes `string` |
| `NullableReferenceTypes` | `false` | Writes `#nullable enable` and `?` on nullable references |
| `Dialect` | `None` | Serializer attributes, see below |
| `Usings` | empty | Always imported, in order, before computed usings |
| `AutoUsings` | `true` | Imports namespaces the code needs (`System` first, then ordinal) |
| `Documentation` | `true` | XML `<summary>` from `Doc(...)` |
| `Header` | auto-generated header | Lines without `//`. `{marker}` is replaced by the generated marker. Keep the marker for stale-file detection |
| `FileName` | `{Name}.cs` | |

## Serializer dialects

| Dialect | Order | Required |
|---|---|---|
| `SerializerDialects.Newtonsoft` | `[JsonProperty(Order = n)]` | `Required = Required.Always` |
| `SerializerDialects.SystemTextJson` | `[JsonPropertyOrder(n)]` | `[JsonRequired]` |

Implement `ISerializerDialect` for anything else.

## Other rendering rules

- `[Obsolete("message")]` for `.Obsolete(...)`.
- Enums and external types are referenced by simple name with a `using`. When a model of the set has
  the same simple name, the type is written fully qualified (`global::...`).
- `NamedTypeRef` is written as its name, importing its namespace when given.
- Extra attributes: `.CSharpAttribute("DataMember(Name = \"x\")", "System.Runtime.Serialization")` on
  model or property builders.
- Decorated properties (docs or attributes) are separated by blank lines; plain ones are not.

## Diagnostics

| Code | Meaning |
|---|---|
| `MWCS001` | A property has the same name as its class (C# error CS0542) |
