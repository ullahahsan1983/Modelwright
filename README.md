# Modelwright

Fluent, code-first contract (DTO) modelling with pluggable generators.

Describe what your public contract looks like with a type-safe fluent API kept **outside** your
domain model. Modelwright resolves it into an intermediate representation (IR), validates it, and
generates committed, reviewable artifacts, starting with C# DTO classes. A verify mode fails CI
when the generated output is out of date.

- **Opt-in exposure:** nothing is public unless a profile declares it.
- **Deterministic order:** contract order is the declaration order, rendered as serializer order
  attributes (Newtonsoft.Json or System.Text.Json).
- **Clean domain models:** no exposure or serialization attributes on source types.
- **Versioned profiles:** `V2 : V1` declares only the differences.
- **Extensible:** conventions, type mappings, validators, emitters and serializer dialects are pluggable.

## Installation

```
dotnet add package Modelwright
dotnet add package Modelwright.CSharp       # C# DTO emitter
dotnet add package Modelwright.AutoMapper   # AutoMapper profile emitter (optional)
dotnet add package Modelwright.Mapster      # Mapster configuration emitter (optional)
dotnet add package Modelwright.JsonSchema   # JSON Schema emitter (optional)
dotnet add package Modelwright.TypeScript   # TypeScript emitter (optional)
dotnet add package Modelwright.Markdown     # Markdown contract reference (optional)
dotnet tool install Modelwright.Tool        # dotnet modelwright write|verify (optional; needs a tool manifest)
```

Current version: 1.3.0 (core with contract snapshots and compatibility policies; C#, AutoMapper, Mapster,
JSON Schema, TypeScript and Markdown emitters; the `dotnet modelwright` tool). See the [roadmap](#roadmap).

## 30-second example

```csharp
public class OrdersV1 : ModelProfile
{
    protected override void Configure(ProfileBuilder profile)
    {
        profile.MapType<byte[], string>();

        profile.Model<Order>(m =>
        {
            m.Doc("A customer order.");
            m.Properties(x => x.Id, x => x.OrderNumber, x => x.Status);
            m.Property(x => x.TotalAmount).As("Total").Required();
            m.Properties(x => x.Customer, x => x.Lines);
        });

        profile.Model<Customer>(m => m.Properties(x => x.Id, x => x.Name));
        profile.Model<OrderLine>(m => m.Named("Line").Properties(x => x.Sku, x => x.Quantity));
    }
}

var result = new ModelwrightRunner(repositoryRoot)
    .Add(new OrdersV1(), job => job.Emit(
        new CSharpEmitter(o => { o.Namespace = "Acme.Api.V1"; o.Dialect = SerializerDialects.SystemTextJson; }),
        "src/Acme.Api/Contracts/V1"))
    .Run(RunMode.Write);   // or RunMode.Verify in CI

result.ThrowIfFailed();
```

## Packages

| Package | Purpose |
|---|---|
| `Modelwright` | Profiles, builder, IR, conventions, validators, runner, contract snapshots and compatibility policies. No dependencies. |
| `Modelwright.CSharp` | C# DTO emitter with Newtonsoft.Json / System.Text.Json dialects. |
| `Modelwright.AutoMapper` | AutoMapper profile emitter (source to contract maps) with partial-method hooks for hand-written configuration. Optional reverse maps. |
| `Modelwright.JsonSchema` | JSON Schema (draft 2020-12) emitter, bundled or one file per model. |
| `Modelwright.TypeScript` | TypeScript interfaces / type aliases and enums. |
| `Modelwright.Markdown` | Markdown contract reference for API consumers. |
| `Modelwright.Mapster` | Mapster `IRegister` emitter with partial-method hooks; optional reverse maps. |
| `Modelwright.Tool` | `dotnet modelwright write\|verify`: builds the project, finds its `IModelwrightSetup` and runs it. |

All packages target .NET 8, .NET 10 and .NET 11.

## Documentation

- [Getting started](docs/getting-started.md)
- [Concepts](docs/concepts.md)
- [Ordering and naming](docs/ordering-and-naming.md)
- [C# emitter](docs/emitters/csharp.md)
- [AutoMapper emitter](docs/emitters/automapper.md)
- [Mapster emitter](docs/emitters/mapster.md)
- [JSON Schema emitter](docs/emitters/jsonschema.md)
- [TypeScript emitter](docs/emitters/typescript.md)
- [Markdown emitter](docs/emitters/markdown.md)
- [Compatibility](docs/compatibility.md)
- [Migrating from attribute-based generators](docs/migration-from-attributes.md)
- [The dotnet modelwright tool](docs/tool.md)
- [CI integration](docs/ci-integration.md)
- [Extensibility](docs/extensibility.md)
- [Diagnostics](docs/diagnostics.md)
- Runnable sample: [samples/Modelwright.Samples.Basic](samples/Modelwright.Samples.Basic)

## Roadmap

- **Later:** a public API baseline, an API reference and a documentation site.

## License

[Apache-2.0](LICENSE)
