# CI integration

Generated files are committed. CI proves they are up to date by running the same runner in
**verify** mode, which never writes and fails when:

- any profile has an error diagnostic;
- a generated file is missing or its content differs (line endings are ignored);
- a file carrying the profile's generated marker is no longer produced (stale);
- the profile changed in a way its [compatibility policy](compatibility.md) rejects (`MW0020`), when
  the job keeps a contract snapshot.

## As a test (recommended)

Share the runner setup between the write entry point and a test:

```csharp
public class ContractsAreUpToDate
{
    [Fact]
    public void Verify_GeneratedContracts_MatchProfiles() =>
        MyContracts.CreateRunner(FindRepositoryRoot()).Verify().ThrowIfFailed();
}
```

`ThrowIfFailed()` produces a report like:

```
Modelwright verify: FAILED
  outdated  src/Api/V2/Order.cs (line 14: expected 'public string Reference { get; set; }', found '...')
  Generated contracts are out of date: run Modelwright in write mode and commit the result.
```

Make sure the test category is included in the pull-request pipeline.

## With the dotnet tool

The [`dotnet modelwright` tool](tool.md) builds the project with the profiles, finds its
`IModelwrightSetup` and runs verify mode, with no entry point of your own:

```yaml
- run: dotnet tool restore
- run: dotnet modelwright verify --project src/Acme.Contracts --configuration Release
```

## As a console step

A small console entry point returning a non-zero exit code works equally well:

```csharp
var result = MyContracts.CreateRunner(root).Run(args[0] == "verify" ? RunMode.Verify : RunMode.Write);
Console.WriteLine(result);
return result.Succeeded ? 0 : 1;
```

## Developer loop

1. Change a profile (or a source type the profile exposes).
2. Run write mode.
3. Commit the profile and the regenerated files together.
