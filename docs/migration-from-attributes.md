# Migrating from attribute-based generators

Many code bases describe their contracts with attributes on the source types, for example
`[ApiField(Name = "Total", Order = 3)]` or `[JsonIgnore]`, and generate or hand-copy DTOs from them.
This guide moves such a contract to Modelwright profiles **without changing the wire contract**, and
uses a contract snapshot to prove it.

The order of steps matters: first reproduce the current contract, then freeze it, and only then
refactor and remove the old attributes.

## 1. Pick a baseline

Start from what clients see today:

- the generated or hand-written DTOs as they are committed now, and
- if you have them, serialized samples (JSON) of each contract version.

Migrate one contract version at a time. Every version becomes its own profile, and later versions
derive from earlier ones (see [Getting started](getting-started.md#3-derive-the-next-version)).

## 2. Bootstrap the profile

There are two ways to start. Pick by how much the old attributes say.

### Small models: `IncludeAll()`

When a model exposes nearly every public member under its own name, start with `IncludeAll()` and
exclude what the old attributes hid:

```csharp
profile.ExcludeFromIncludeAll((type, member) => member.IsDefined(typeof(JsonIgnoreAttribute), inherit: true));

profile.Model<Order>(m => m.IncludeAll());
```

`IncludeAll()` appends the public readable members that are not declared or removed: base-type members
first, then each type's members in source order. It is reported as `MW0006` (information) as a
reminder that exposure is not explicit yet.

A member that needs anything else (a new name, `Required`, a type override) has to be declared with
`Property(...)`. Declared members come **before** the members `IncludeAll()` appends, so restore the old
position with a placement hint, e.g. `m.Property(x => x.TotalAmount).As("Total").After(x => x.Currency)`.
For models with many such members, scaffold instead.

### Larger models: scaffold the declarations once

Write a throwaway reflection helper that reads the old attributes and prints profile code in the old
order, paste its output into the profile, and delete the helper. The profile is then source code you
own, not a translation layer that has to be kept.

```csharp
// One-off: prints profile declarations from the legacy attributes. Delete it after the migration.
public static string Scaffold(params Type[] types)
{
    var sb = new StringBuilder();
    foreach (var type in types)
    {
        sb.AppendLine($"profile.Model<{type.Name}>(m =>");
        sb.AppendLine("{");
        var fields = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(p => (Property: p, Field: p.GetCustomAttribute<ApiFieldAttribute>()))
            .Where(x => x.Field is not null)
            .OrderBy(x => x.Field!.Order);
        foreach (var (property, field) in fields)
        {
            sb.Append($"    m.Property(x => x.{property.Name})");
            if (field!.Name is { } name && name != property.Name) sb.Append($".As(\"{name}\")");
            if (field.Required) sb.Append(".Required()");
            if (property.GetCustomAttribute<ObsoleteAttribute>() is { } obsolete)
                sb.Append(obsolete.Message is null ? ".Obsolete()" : $".Obsolete(\"{obsolete.Message}\")");
            sb.AppendLine(";");
        }
        sb.AppendLine("});");
        sb.AppendLine();
    }
    return sb.ToString();
}
```

Output for one model:

```csharp
profile.Model<Order>(m =>
{
    m.Property(x => x.Id).Required();
    m.Property(x => x.Amount).Obsolete("Use Total.");
    m.Property(x => x.TotalAmount).As("Total");
});
```

Adapt the helper to your attributes, and extend it for whatever else they carry (documentation, type
conversions, class renames).

### Translating attribute meanings

| What the old attribute said | Profile |
|---|---|
| Member is exposed | `Property(x => x.M)` (declaration order is contract order) |
| Member is hidden | Do not declare it; with `IncludeAll()`, `Remove(x => x.M)` or `ExcludeFromIncludeAll` |
| Contract name differs | `.As("Name")` |
| Explicit order number | Declaration order; `First()`, `After(...)`, `Before(...)` in derived profiles |
| Required / not null | `.Required()`, `.Nullable(false)` |
| Obsolete | `.Obsolete("message")` |
| Description | `.Doc("...")` (model or property) |
| Class name differs | `m.Named("Name")`; every reference to the source type uses the new name |
| Type conversion (e.g. `byte[]` as Base64 text) | `profile.MapType<byte[], string>()` or `.AsType<T>()` |
| Property of a hand-written type | `.AsType(TypeRef.Named("Money", "Acme.Api"))` |
| Extra attribute copied to the DTO | `.CSharpAttribute("DataMember(Name = \"x\")", "System.Runtime.Serialization")` |
| Value computed in the mapping | `m.Computed<T>("Name")` with `.MapFrom(...)` or `.MapManually()` |

Every complex type a property uses must be a model of the same profile, mapped with `MapType`, or
allowed with `ExternalType`; otherwise the run fails with `MW0002`.

## 3. Reproduce the current output

Generate into a scratch directory first and compare with the existing DTOs. Set the
[C# emitter options](emitters/csharp.md) to match the old style (`Dialect`, `TypeNameStyle`,
`CollectionStyle`, `NullableReferenceTypes`, `Partial`, `Namespace`), so the diff only shows real
differences.

What to look for:

- **Property order.** The emitter writes explicit order metadata (`[JsonProperty(Order = n)]`,
  `[JsonPropertyOrder(n)]`). If the old DTOs relied on reflection order, check that the declared order is
  what clients actually received.
- **Names, nullability and required flags**, including properties of nested models.
- **Members that were exposed by accident.** Keep them in this version; drop them in the next one.

If the old DTOs looked very different, compare payloads instead of source: serialize the same object
through the old and the new DTO in a test and compare the JSON.

When the output matches, point the emitter at the real output directory, run write mode, and commit.

## 4. Freeze the contract

Add a snapshot to the job and make the profile strict while the migration goes on:

```csharp
runner.Add(new OrdersV1(), job => job.Emit(csharp, "Generated/V1").Snapshot("Contracts"));

profile.Policy(CompatibilityPolicy.Strict);
```

The first run writes `Contracts/OrdersV1.contract.json` from the reproduced contract. From now on every
run, including verify in CI, fails with `MW0020` if the profile changes the contract in any way. See
[Compatibility](compatibility.md).

## 5. Make exposure explicit

Replace `IncludeAll()` with explicit declarations, model by model. The strict snapshot catches every
mistake: a forgotten member is a removal, a member in the wrong place is a reorder. Done right, write mode
changes no files.

## 6. Remove the old attributes

Once all profiles are explicit and verify passes:

1. Remove the old generator and its attributes from the source types, along with `ExcludeFromIncludeAll`
   filters and scaffolding helpers.
2. Run verify. Nothing may change: the profile no longer depends on the attributes.
3. Set the policy the contract should keep. `AdditiveOnly` suits a published version, which may still
   grow; new behaviour that breaks clients goes into a new profile version.

## Checklist

- [ ] One profile per contract version; later versions derive from earlier ones.
- [ ] Generated output matches the old DTOs (or payloads match).
- [ ] Snapshot committed; `Strict` during the migration.
- [ ] No `IncludeAll()` left (no `MW0006` in the report).
- [ ] Old attributes, generator and helpers removed; verify passes.
- [ ] Final policy set (`AdditiveOnly` for published versions).
