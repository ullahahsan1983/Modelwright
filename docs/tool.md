# The `dotnet modelwright` tool (`Modelwright.Tool`)

The tool runs write or verify mode without an entry point of your own: it builds the project that holds
your profiles, finds its setup classes and runs them.

## Setup

Install the tool into the repository's tool manifest, using the same version as the Modelwright
packages:

```
dotnet new tool-manifest      # once per repository
dotnet tool install Modelwright.Tool
```

In the project that holds the profiles (a class library or a console project), add a public class
implementing `IModelwrightSetup`. It builds the same runner you would build in a test:

```csharp
public sealed class ContractsSetup : IModelwrightSetup
{
    public ModelwrightRunner CreateRunner(string rootDirectory) =>
        new ModelwrightRunner(rootDirectory)
            .Add(new OrdersV1(), job => job.Emit(new CSharpEmitter(o => o.Namespace = "Acme.Api.V1"), "src/Acme.Api/Contracts/V1"))
            .Add(new OrdersV2(), job => job.Emit(new CSharpEmitter(o => o.Namespace = "Acme.Api.V2"), "src/Acme.Api/Contracts/V2"));
}
```

The class needs a public parameterless constructor. A project may have several setups; the tool runs
all of them in order of their full names.

## Usage

```
dotnet modelwright write  --project src/Acme.Contracts
dotnet modelwright verify --project src/Acme.Contracts
```

| Option | Meaning |
|---|---|
| `-p`, `--project <path>` | Project file, or a directory with one project file. Default: the current directory. |
| `-r`, `--root <dir>` | Directory passed to `CreateRunner`; output paths are relative to it. Default: the current directory. |
| `-c`, `--configuration <name>` | Build configuration. Default: `Debug`. |
| `-f`, `--framework <tfm>` | Target framework of a multi-targeted project. Default: the newest one the tool's runtime can load. |
| `--no-build` | Use the existing build output. |
| `-a`, `--assembly <path>` | Load this built assembly instead of building a project. |
| `-s`, `--setup <name>` | Run only this setup (simple or full class name); repeatable. |
| `-h`, `--help`, `--version` | Help and version. |

Run the tool from the repository root and the default root is the repository root, so the paths in the
setup read the same as in a test.

The output is the runner's report, one block per setup:

```
Building /repo/src/Acme.Contracts/Acme.Contracts.csproj...
Acme.Contracts.ContractsSetup:
Modelwright verify: FAILED
  outdated  src/Acme.Api/Contracts/V2/Order.cs (line 14: expected 'public string Reference { get; set; }', found '...')
  Generated contracts are out of date: run Modelwright in write mode and commit the result.
```

| Exit code | Meaning |
|---|---|
| `0` | Succeeded |
| `1` | A profile has errors, or (verify) generated files are out of date |
| `2` | The tool could not run: invalid arguments, build failure, no setup found, version mismatch, or a setup threw |

## In CI

```yaml
- run: dotnet tool restore
- run: dotnet modelwright verify --project src/Acme.Contracts --configuration Release
```

See [CI integration](ci-integration.md) for the other ways to run verify mode.

## How it works

1. Without `--assembly`, the tool reads the project's output path and target frameworks with
   `dotnet msbuild -getProperty`, then builds it with `dotnet build` (unless `--no-build`). The build
   sets `CopyLocalLockFileAssemblies=true`, so that the output directory of a class library also holds its
   package dependencies.
2. It loads the output assembly into its own load context, resolving dependencies from the project's
   `.deps.json` and output directory. The `Modelwright` assembly itself is shared with the tool, so the
   setup and the tool agree on `IModelwrightSetup` and `ModelwrightRunner`; the emitter packages come from
   the project.
3. It creates each setup, calls `CreateRunner(root)` and runs the chosen mode.

Constraints that follow from this:

- **Versions.** The project's `Modelwright` version must have the same major version as the tool and must
  not be newer than it. Keep the tool and the packages on the same version.
- **Runtime.** The tool runs on the newest of its target frameworks (.NET 8, 10, 11) that the .NET SDK in
  use supports, and can only load a project built for that runtime or an older one. With a multi-targeted project it picks the newest target
  framework it can load; pass `--framework` to choose another.
- **Shared frameworks.** Only the base .NET runtime is available. A setup that needs ASP.NET Core or
  Windows Desktop assemblies (for example because the domain types live in a web project) cannot be
  loaded; move the domain types or the profiles to a class library, or use a console entry point
  ([CI integration](ci-integration.md#as-a-console-step)).
- With `--no-build` on a class library, package dependencies are only in the output directory if the last
  build copied them (`CopyLocalLockFileAssemblies`); otherwise build through the tool.
