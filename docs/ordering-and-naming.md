# Ordering and naming

## Order

Contract order is explicit and deterministic:

1. Declared properties in declaration order (`Property`, `Properties`, `Computed`).
2. With `IncludeAll()`, remaining public members are appended: base-type members first, then in
   metadata (source) order.
3. Placement hints are applied in declaration order: `First()`, `After(anchor)`, `Before(anchor)`.
   An anchor is a source member (`After(x => x.Id)`) or a contract name (`After("OrderId")`).
   A missing anchor is error `MW0004`.

Re-declaring a member (for example in a derived profile) amends it **without** moving it; use a
placement hint to move it.

Each property gets a 1-based `Order` used by emitters, for example `[JsonProperty(Order = 3)]`, so the
serializer follows the contract order regardless of reflection order.

### Versioning advice

- To keep existing clients stable, **append** new properties to an existing contract version.
- Inserting in the middle renumbers the following properties. That is a visible change in generated
  code and is best reserved for new contract versions.

## Naming

- `ModelBuilder.Named("Event")` renames a model; every property that refers to the source type
  (including inside collections and dictionaries) uses the new name.
- `PropertyBuilder.As("Total")` renames a property.
- Names must be identifiers (`MW0005`) and unique within their scope (`MW0001`, `MW0003`).
- Emitters handle language rules, for example the C# emitter escapes keywords (`@class`) and rejects
  a property named like its class (`MWCS001`).
