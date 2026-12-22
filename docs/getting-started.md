# Getting started

This walks through the runnable sample in `samples/Modelwright.Samples.Basic`.

## 1. Reference the packages

The project that holds your profiles references `Modelwright`, the emitter packages you need
(for example `Modelwright.CSharp` or `Modelwright.TypeScript`; see [Packages](../README.md#packages)),
and the assembly containing your source (domain) types. Your runtime
projects do **not** reference Modelwright; they only compile the generated files.

## 2. Write a profile

A profile describes one contract surface. Only declared members are exposed, in declaration order.

```csharp
public class OrdersV1 : ModelProfile
{
    protected override void Configure(ProfileBuilder profile)
    {
        profile.MapType<byte[], string>();               // byte[] travels as Base64 text

        profile.Model<Order>(m =>
        {
            m.Doc("A customer order.");
            m.Properties(x => x.Id, x => x.OrderNumber, x => x.Status);
            m.Property(x => x.ShippedAt).Doc("When the order left the warehouse.");
            m.Property(x => x.TotalAmount).As("Total").Required();
            m.Properties(x => x.Currency, x => x.Customer, x => x.Lines);
        });

        profile.Model<Customer>(m => m.Properties(x => x.Id, x => x.Name, x => x.Email));

        profile.Model<OrderLine>(m =>
        {
            m.Named("Line");                               // renamed everywhere it is referenced
            m.Properties(x => x.LineNumber, x => x.Sku, x => x.Quantity, x => x.UnitPrice);
        });
    }
}
```

Every complex type a property refers to (`Customer`, `List<OrderLine>`) must be declared as a model
in the same profile, mapped with `MapType`, or allowed with `ExternalType`; otherwise the run fails
with `MW0002`. Enums are used as-is.

## 3. Derive the next version

```csharp
public class OrdersV2 : OrdersV1
{
    protected override void Configure(ProfileBuilder profile)
    {
        base.Configure(profile);

        profile.Model<Order>(m =>
        {
            m.Property(x => x.CreatedAt).After(x => x.OrderNumber);
            m.Property(x => x.Tags);
            m.Property(x => x.Signature).Obsolete("Use the documents endpoint.");
            m.Computed<int>("LineCount").Doc("Number of lines; computed by the mapping.");
        });

        profile.Model<Customer>(m => m.Remove(x => x.Email));
    }
}
```

## 4. Wire profiles to emitters

```csharp
public static ModelwrightRunner CreateRunner(string sampleDirectory) =>
    new ModelwrightRunner(sampleDirectory)
        .Add(new OrdersV1(), job => job.Emit(CSharp("Sample.Api.V1"), "Generated/V1").Snapshot("Contracts"))
        .Add(new OrdersV2(), job => job.Emit(CSharp("Sample.Api.V2"), "Generated/V2").Snapshot("Contracts"));

private static CSharpEmitter CSharp(string ns) => new(o =>
{
    o.Namespace = ns;
    o.Dialect = SerializerDialects.SystemTextJson;
    o.Sealed = true;
});
```

Output directories are relative to the root passed to the runner. `Snapshot("Contracts")` keeps a
contract snapshot per profile; with `profile.Policy(...)` (the sample uses `AdditiveOnly` for V1 and
`Strict` for V2) every run rejects changes the policy does not allow. See [compatibility](compatibility.md).

## 5. Generate and verify

```
dotnet run --project samples/Modelwright.Samples.Basic -- write
dotnet run --project samples/Modelwright.Samples.Basic -- verify
```

Commit the generated files. In CI, run verify (see [CI integration](ci-integration.md)).

Generated V2 `Order` (excerpt):

```csharp
/// <summary>
/// A customer order.
/// </summary>
public sealed partial class Order
{
    [JsonPropertyOrder(1)]
    public Guid Id { get; set; }

    [JsonPropertyOrder(2)]
    public string OrderNumber { get; set; }

    [JsonPropertyOrder(3)]
    public DateTime CreatedAt { get; set; }
    ...
```
