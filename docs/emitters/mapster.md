# Mapster emitter (`Modelwright.Mapster`)

Emits one Mapster `IRegister` class with a configuration from each model's source type to its contract
class. The generated file only contains source text; the package has no Mapster dependency. The project
that compiles the file references Mapster.

```csharp
new MapsterRegisterEmitter(o =>
{
    o.Namespace = "Acme.Api.Mapping";          // required: namespace of the register class
    o.ClassName = "ContractsMapping";          // required
    o.DestinationNamespace = "Acme.Api.V2";    // required: namespace of the C# contract classes
});
```

Register it next to the C# emitter of the same profile, and load it with `TypeAdapterConfig.Scan(...)` or
`config.Apply(new ContractsMapping())`.

## What is generated

| Property | Generated configuration |
|---|---|
| Contract name equals the source member name | Nothing: Mapster maps it by naming convention |
| Renamed with `As(...)` | `.Map(dest => dest.Name, src => src.Member)` |
| `MapFrom(x => x.A.B)` | `.Map(dest => dest.Name, src => src.A.B)` |
| `NotMapped()` | `.Ignore(dest => dest.Name)` |
| `MapManually()` | Nothing; listed in a comment above the configuration |
| Computed without `MapFrom`/`NotMapped`/`MapManually` | Nothing, and warning `MWMS001` |

```csharp
public partial class ContractsMapping : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        var orderMap = config.NewConfig<global::Acme.Domain.Order, global::Acme.Api.V2.Order>()
            .Map(dest => dest.Total, src => src.TotalAmount);
        ConfigureOrder(orderMap);

        ConfigureAdditionalMaps(config);
    }

    partial void ConfigureOrder(TypeAdapterSetter<global::Acme.Domain.Order, global::Acme.Api.V2.Order> map);

    partial void ConfigureAdditionalMaps(TypeAdapterConfig config);
}
```

Implement the hooks you need in a hand-written partial class, as with the
[AutoMapper emitter](automapper.md#hand-written-configuration-hooks).

## Reverse maps

`ReverseMaps` selects models that also get a contract → source configuration and a
`Configure{Model}Reverse` hook:

| Property | Reverse configuration |
|---|---|
| Source member of the same name, writable | Nothing (convention) |
| Renamed, source member writable | `.Map(dest => dest.Member, src => src.Name)` |
| `MapManually()` | Nothing; listed in a comment, map it in the reverse hook |
| Computed, `MapFrom` path, `NotMapped()`, read-only source member | Not written back; when the source type has a writable member with the property's name, `.Ignore(dest => dest.Name)` stops Mapster from filling it by convention |

## Options

Same as the [AutoMapper emitter](automapper.md#options): `Namespace`, `ClassName`,
`DestinationNamespace`, `Hooks`, `FileScopedNamespace`, `Indent`, `NewLine`, `Header`, `FileName`
(`{ClassName}.g.cs`), `Include`, and `ReverseMaps` (default none).
