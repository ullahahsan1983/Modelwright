# TypeScript emitter (`Modelwright.TypeScript`)

Emits TypeScript declarations for the models and enums of a profile.

```csharp
new TypeScriptEmitter(o => o.PropertyName = JsonNamingPolicy.CamelCase.ConvertName);
```

```ts
export enum OrderStatus {
  Draft = 0,
  Confirmed = 1,
}

/** A customer order. */
export interface Order {
  id?: string;
  status?: OrderStatus;
  /** When the order left the warehouse. */
  shippedAt?: string | null;
  total: number;
  lines?: Line[];
}
```

## Options

| Option | Default | Notes |
|---|---|---|
| `Layout` | `SingleFile` | `FilePerType`: one file per model and enum with `import type` between them |
| `FileName` | `{Profile}.ts` | Single file |
| `TypeFileName` | `{Name}.ts` | File per type |
| `ImportExtension` | none | e.g. `.js` for ES module imports |
| `Declaration` | `Interface` | `TypeAlias` writes `export type Order = { ... };` |
| `EnumStyle` | `NumericEnum` | `StringEnum` (`Open = 'Open'`) or `StringUnion` (`'Open' \| 'Closed'`); `EnumMemberName` renames the strings |
| `PropertyName` | unchanged | e.g. `JsonNamingPolicy.CamelCase.ConvertName`; names that are not identifiers are quoted |
| `OptionalWhenNotRequired` | `true` | Properties without `Required()` are optional (`name?:`) |
| `ReadonlyProperties` | `false` | |
| `TypeName` | none | TypeScript type for external and named types; without it they are `unknown` (`MWTS001`) |
| `Documentation` | `true` | JSDoc from `Doc(...)`, `@deprecated` from `Obsolete(...)` |
| `Indent`, `Header` | two spaces, marker header | Keep `{marker}` in a custom header for stale-file detection |

## Type mapping

Numbers (all integer and floating-point kinds, `Decimal`) are `number`; strings, `Guid`, dates and times,
`Uri`, `Char` and `Binary` (Base64) are `string`; `Object` is `unknown`. Collections are `T[]` and
dictionaries `Record<string, T>` (JSON object keys are strings). Nullable types get `| null`.
