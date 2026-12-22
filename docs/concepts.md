# Concepts

```
ModelProfile.Configure ──► ProfileDefinition ──► model conventions ──► ContractResolver ──► ContractSet (IR)
                                                                         │ type conventions        │
                                                                         │ built-in type rules     ├─► validators
                                                                                                   └─► emitters ──► runner (write / verify)
```

## Profile

`ModelProfile` describes one contract surface, typically one API version. Its `Name` (class name by
default) appears in diagnostics and in the marker written into generated files. Profiles may derive
from each other; the derived `Configure` calls `base.Configure(profile)` and then amends.

## Builders and definitions

`ProfileBuilder`, `ModelBuilder<T>` and `PropertyBuilder<T>` record configuration into mutable
*definitions* (`ProfileDefinition`, `ModelDefinition`, `PropertyDefinition`). Builders expose their
`Definition` so extension methods can add features (the C# emitter's `.CSharpAttribute(...)` is one).

| Model builder | Purpose |
|---|---|
| `Property(x => x.M)` | Expose a member (appends; re-declaring amends without moving) |
| `Properties(x => x.A, x => x.B)` | Expose several members in order |
| `Computed<T>("Name")` | A property without a source member; give it a mapping source with `MapFrom` |
| `Named`, `Doc`, `Annotate` | Contract name, documentation, free-form metadata |
| `Remove(x => x.M)` / `Remove("Name")` | Remove a property (e.g. in a derived profile) |
| `IncludeAll()` | Migration aid: append all undeclared public members (reported as `MW0006`) |

| Property builder | Purpose |
|---|---|
| `As("Name")` | Contract name |
| `Doc`, `Required`, `Nullable`, `Obsolete` | Metadata |
| `AsType<T>()` / `AsType(TypeRef)` | Override the resolved type |
| `First()`, `After(...)`, `Before(...)` | Placement, see [ordering](ordering-and-naming.md) |
| `Annotate(key, value)` | Free-form metadata for emitters |
| `MapFrom(x => x.A.B)` | Mapping source path (instead of the source member); used by mapping emitters |
| `NotMapped()` | Mapping emitters ignore the property explicitly |
| `MapManually()` | Hand-written mapping configuration supplies the value; mapping emitters leave it alone |

| Profile builder | Purpose |
|---|---|
| `Model<T>(...)`, `RemoveModel<T>()` | Declare/amend or remove a model |
| `MapType<TSource, TTarget>()`, `MapType<TSource>(TypeRef)` | Map a CLR type |
| `ExternalType<T>()` | Use a type as-is |
| `ExcludeFromIncludeAll(predicate)` | Member filter for `IncludeAll()` |
| `AddConvention`, `AddTypeConvention`, `AddValidator` | Extensibility |
| `Policy(CompatibilityPolicy)` | Changes allowed against the committed snapshot, see [compatibility](compatibility.md) |
| `AcceptBreakingChange(subject, reason)` | Accept a change the policy rejects |

## Intermediate representation (IR)

`ContractSet` → `ContractModel` → `ContractProperty` with a `TypeRef`:

| TypeRef | Meaning |
|---|---|
| `PrimitiveTypeRef` | Serializer-neutral primitive (`String`, `Int32`, `Guid`, `DateTime`, `Binary`, …) |
| `ModelTypeRef` | Another model of the set, by contract name |
| `EnumTypeRef` | Enum used as-is |
| `ExternalTypeRef` | Other CLR type used as-is |
| `NamedTypeRef` | A type known only by name (e.g. a hand-written class next to the generated ones); `TypeRef.Named("X")` |

`ContractSet.Enums` lists the enums the models use (also inside collections and dictionaries) with their
members and values, named by simple name (full name when two share one).
| `CollectionTypeRef` / `DictionaryTypeRef` | Containers |

`IsNullable` is set for `Nullable<T>` members and by `.Nullable()`. Each `ContractProperty` also carries its
mapping metadata: `Mapping` (`Source`, `Ignore` or `Manual`) and `SourcePath` (the member path to map
from; the source member by default, empty for a computed property without `MapFrom`).

The IR is the only input of validators and emitters.

## Type resolution

For each property type (after unwrapping `Nullable<T>`): type conventions in registration order
(`MapType`, `ExternalType`, custom `ITypeConvention`) → declared models → primitives → enums →
dictionaries → arrays/enumerables → otherwise unresolved (`MW0002`).

## Conventions and validators

- `IModelConvention` runs on definitions before resolution (for example a naming rule).
- `IContractValidator` runs on the IR. Built-ins check duplicate model/property names, identifiers
  and empty models. Any error stops generation for that profile.
- See [Extensibility](extensibility.md) for examples of both, and of type conventions and annotations.

## Emitters

`IEmitter.Emit(EmitContext)` returns `EmittedFile`s (relative path and content) and never touches the
file system. `EmitContext.GeneratedMarker` must appear in each file so the runner can recognise its
own stale files. Available emitters: [C#](emitters/csharp.md), [AutoMapper](emitters/automapper.md),
[Mapster](emitters/mapster.md), [JSON Schema](emitters/jsonschema.md), [TypeScript](emitters/typescript.md) and
[Markdown](emitters/markdown.md); [Extensibility](extensibility.md) shows how to write your own.

## Runner

`ModelwrightRunner` runs each profile independently: build → resolve → validate → emit → write or
verify. Comparison ignores line-ending differences. Files in an output directory that carry the
profile's marker but are no longer produced are *stale*: reported in verify mode, deleted in write
mode. Hand-written files (no marker) are never touched.
The [`dotnet modelwright` tool](tool.md) runs the runner that an `IModelwrightSetup` in your project creates.
