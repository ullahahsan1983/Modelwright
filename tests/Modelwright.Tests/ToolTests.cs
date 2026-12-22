using Modelwright.Samples.Basic;
using Modelwright.Tool;

namespace Modelwright.Tests;

public class ToolArgumentsTests
{
    [Fact]
    public void Parse_VerifyWithOptions_ReadsAll()
    {
        var arguments = ToolArguments.Parse(
            ["verify", "-p", "src/Contracts", "--root", "..", "-c", "Release", "-f", "net10.0", "--no-build", "-s", "A", "--setup", "B"],
            out var error);

        Assert.Null(error);
        Assert.NotNull(arguments);
        Assert.Equal(RunMode.Verify, arguments.Mode);
        Assert.Equal("src/Contracts", arguments.Project);
        Assert.Equal("..", arguments.Root);
        Assert.Equal("Release", arguments.Configuration);
        Assert.Equal("net10.0", arguments.Framework);
        Assert.True(arguments.NoBuild);
        Assert.Equal(["A", "B"], arguments.Setups);
    }

    [Fact]
    public void Parse_WriteOnly_UsesDefaults()
    {
        var arguments = ToolArguments.Parse(["write"], out _)!;

        Assert.Equal(ToolCommand.Run, arguments.Command);
        Assert.Equal(RunMode.Write, arguments.Mode);
        Assert.Equal("Debug", arguments.Configuration);
        Assert.Null(arguments.Project);
        Assert.Empty(arguments.Setups);
    }

    [Theory]
    [InlineData(new string[0], "Specify a command")]
    [InlineData(new[] { "--no-build" }, "Specify a command")]
    [InlineData(new[] { "verify", "--project" }, "needs a value")]
    [InlineData(new[] { "verify", "-p", "--no-build" }, "needs a value")]
    [InlineData(new[] { "verify", "--frob" }, "Unknown option")]
    [InlineData(new[] { "verify", "write" }, "Unexpected argument")]
    [InlineData(new[] { "verify", "-a", "x.dll", "-p", "x.csproj" }, "cannot be combined")]
    public void Parse_InvalidArguments_ReportsError(string[] args, string message)
    {
        var arguments = ToolArguments.Parse(args, out var error);

        Assert.Null(arguments);
        Assert.Contains(message, error);
    }

    [Theory]
    [InlineData("--help", "Help")]
    [InlineData("-h", "Help")]
    [InlineData("--version", "Version")]
    public void Parse_InformationOption_ReturnsCommand(string option, string expected) =>
        Assert.Equal(expected, ToolArguments.Parse([option], out _)!.Command.ToString());
}

public class ProjectBuilderTests
{
    [Theory]
    [InlineData("net8.0;net10.0;net11.0", 11, "net11.0")]
    [InlineData("net8.0;net10.0;net11.0", 10, "net10.0")]
    [InlineData("net11.0;net8.0", 9, "net8.0")]
    [InlineData("netstandard2.0;net8.0-windows", 8, "net8.0-windows")]
    [InlineData("net10.0", 8, null)]
    [InlineData("netstandard2.0;net48", 11, null)]
    public void PickFramework_TargetFrameworks_PicksNewestLoadable(string frameworks, int runtime, string? expected) =>
        Assert.Equal(expected, ProjectBuilder.PickFramework(frameworks, runtime));

    [Fact]
    public void ProjectProperties_MsbuildJson_IsRead()
    {
        var properties = ProjectProperties.Parse(
            """{ "Properties": { "TargetPath": "C:\\out\\A.dll", "TargetFramework": "", "TargetFrameworks": "net8.0;net10.0" } }""");

        Assert.Equal(@"C:\out\A.dll", properties.TargetPath);
        Assert.Equal("", properties.TargetFramework);
        Assert.Equal("net8.0;net10.0", properties.TargetFrameworks);
    }

    [Fact]
    public void ProjectProperties_NotJson_Throws() =>
        Assert.Throws<ToolException>(() => ProjectProperties.Parse("MSBUILD : error MSB1001: Unknown switch."));

    [Fact]
    public void FindProject_Directory_FindsSingleProject()
    {
        using var directory = new TempDirectory();
        File.WriteAllText(Path.Combine(directory.Path, "A.csproj"), "<Project />");
        File.WriteAllText(Path.Combine(directory.Path, "notes.txt"), "");

        Assert.Equal(Path.Combine(directory.Path, "A.csproj"), ProjectBuilder.FindProject(null, directory.Path));
        Assert.Equal(Path.Combine(directory.Path, "A.csproj"), ProjectBuilder.FindProject("A.csproj", directory.Path));
    }

    [Fact]
    public void FindProject_NoneOrSeveral_Throws()
    {
        using var directory = new TempDirectory();
        Assert.Contains("No project file", Assert.Throws<ToolException>(() => ProjectBuilder.FindProject(null, directory.Path)).Message);

        File.WriteAllText(Path.Combine(directory.Path, "A.csproj"), "<Project />");
        File.WriteAllText(Path.Combine(directory.Path, "B.csproj"), "<Project />");
        Assert.Contains("More than one", Assert.Throws<ToolException>(() => ProjectBuilder.FindProject(null, directory.Path)).Message);
        Assert.Contains("does not exist", Assert.Throws<ToolException>(() => ProjectBuilder.FindProject("missing", directory.Path)).Message);
    }

    [Fact]
    public void BuildAndLocate_MultiTargeted_BuildsPickedFramework()
    {
        var processes = new FakeProcesses(framework => framework is null
            ? """{ "Properties": { "TargetPath": "", "TargetFramework": "", "TargetFrameworks": "net8.0;net10.0" } }"""
            : $$"""{ "Properties": { "TargetPath": "{{Json(typeof(ToolArgumentsTests).Assembly.Location)}}", "TargetFramework": "{{framework}}", "TargetFrameworks": "net8.0;net10.0" } }""");

        var path = new ProjectBuilder(processes, "dotnet").BuildAndLocate(@"C:\src\A\A.csproj", "Release", null, noBuild: false, runtimeMajor: 10);

        Assert.Equal(typeof(ToolArgumentsTests).Assembly.Location, path);
        var build = Assert.Single(processes.Calls, c => c[0] == "build");
        Assert.Equal(["build", @"C:\src\A\A.csproj", "-c", "Release", "-nologo", "-v", "q", "-p:CopyLocalLockFileAssemblies=true", "-f", "net10.0"], build);
    }

    [Fact]
    public void BuildAndLocate_NoBuild_DoesNotBuild()
    {
        var processes = new FakeProcesses(_ =>
            $$"""{ "Properties": { "TargetPath": "{{Json(typeof(ToolArgumentsTests).Assembly.Location)}}", "TargetFramework": "net8.0", "TargetFrameworks": "" } }""");

        new ProjectBuilder(processes, "dotnet").BuildAndLocate(@"C:\src\A\A.csproj", "Debug", null, noBuild: true, runtimeMajor: 8);

        Assert.DoesNotContain(processes.Calls, c => c[0] == "build");
    }

    [Fact]
    public void BuildAndLocate_NewerTargetThanRuntime_Throws()
    {
        var processes = new FakeProcesses(_ => """{ "Properties": { "TargetPath": "x.dll", "TargetFramework": "net11.0", "TargetFrameworks": "" } }""");

        var error = Assert.Throws<ToolException>(() =>
            new ProjectBuilder(processes, "dotnet").BuildAndLocate(@"C:\src\A\A.csproj", "Debug", null, noBuild: false, runtimeMajor: 10));

        Assert.Contains("targets net11.0", error.Message);
    }

    [Fact]
    public void BuildAndLocate_BuildFails_ReportsOutput()
    {
        var processes = new FakeProcesses(
            _ => """{ "Properties": { "TargetPath": "x.dll", "TargetFramework": "net8.0", "TargetFrameworks": "" } }""",
            buildResult: new ProcessResult(1, "A.cs(1,1): error CS1002: ; expected", ""));

        var error = Assert.Throws<ToolException>(() =>
            new ProjectBuilder(processes, "dotnet").BuildAndLocate(@"C:\src\A\A.csproj", "Debug", null, noBuild: false, runtimeMajor: 8));

        Assert.Contains("CS1002", error.Message);
    }

    private static string Json(string value) => value.Replace(@"\", @"\\");
}

public class SetupLoaderTests
{
    [Theory]
    [InlineData("1.2.0", "1.2.0")]
    [InlineData("1.1.0", "1.2.0")]
    [InlineData("1.0.0", "1.3.1")]
    public void CheckVersion_SameMajorNotNewer_Passes(string referenced, string tool) =>
        SetupLoader.CheckVersion(Version.Parse(referenced), Version.Parse(tool));

    [Theory]
    [InlineData("1.3.0", "1.2.0")]
    [InlineData("2.0.0", "1.9.0")]
    [InlineData("1.2.0", "2.0.0")]
    public void CheckVersion_NewerOrOtherMajor_Throws(string referenced, string tool) =>
        Assert.Throws<ToolException>(() => SetupLoader.CheckVersion(Version.Parse(referenced), Version.Parse(tool)));

    [Fact]
    public void FindSetups_SampleAssembly_FindsPublicSetups()
    {
        var setups = SetupLoader.FindSetups(typeof(SampleSetup).Assembly, []);

        Assert.Equal([typeof(SampleSetup)], setups);
    }

    [Fact]
    public void FindSetups_TestAssembly_SkipsAbstractAndWithoutParameterlessConstructor()
    {
        var setups = SetupLoader.FindSetups(typeof(SetupLoaderTests).Assembly, []);

        Assert.Equal([typeof(FirstTestSetup), typeof(SecondTestSetup)], setups);
    }

    [Fact]
    public void FindSetups_ByName_FiltersAndRejectsUnknown()
    {
        var assembly = typeof(SetupLoaderTests).Assembly;

        Assert.Equal([typeof(SecondTestSetup)], SetupLoader.FindSetups(assembly, ["SecondTestSetup"]));
        Assert.Equal([typeof(FirstTestSetup)], SetupLoader.FindSetups(assembly, [typeof(FirstTestSetup).FullName!]));
        Assert.Contains("'Missing'", Assert.Throws<ToolException>(() => SetupLoader.FindSetups(assembly, ["Missing"])).Message);
    }

    [Fact]
    public void FindSetups_AssemblyWithoutSetups_Throws() =>
        Assert.Throws<ToolException>(() => SetupLoader.FindSetups(typeof(ModelProfile).Assembly, []));
}

public class ModelwrightToolTests
{
    [Fact]
    public void Run_VerifySampleAssembly_Succeeds()
    {
        var (exitCode, output, error) = Run(
            "verify", "--assembly", typeof(SampleSetup).Assembly.Location,
            "--root", Path.Combine(SampleContractsTests.FindRepositoryRoot(), "samples", "Modelwright.Samples.Basic"));

        Assert.True(exitCode == ModelwrightTool.Succeeded, output + error);
        Assert.Contains("Modelwright.Samples.Basic.SampleSetup:", output);
        Assert.Contains("Modelwright verify: succeeded", output);
    }

    [Fact]
    public void Run_VerifyEmptyRoot_FailsWithMissingFiles()
    {
        using var root = new TempDirectory();

        var (exitCode, output, _) = Run("verify", "--assembly", typeof(SampleSetup).Assembly.Location, "--root", root.Path);

        Assert.Equal(ModelwrightTool.Failed, exitCode);
        Assert.Contains("missing", output);
        Assert.Empty(Directory.GetFiles(root.Path, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void Run_WriteIntoEmptyRoot_CreatesFiles()
    {
        using var root = new TempDirectory();

        var (exitCode, _, _) = Run("write", "--assembly", typeof(SampleSetup).Assembly.Location, "--root", root.Path);

        Assert.Equal(ModelwrightTool.Succeeded, exitCode);
        Assert.True(File.Exists(Path.Combine(root.Path, "Generated", "V1", "Order.cs")));
        Assert.True(File.Exists(Path.Combine(root.Path, "Contracts", "OrdersV2.contract.json")));
    }

    [Fact]
    public void Run_InvalidArguments_ReturnsToolError()
    {
        var (exitCode, _, error) = Run("check");

        Assert.Equal(ModelwrightTool.ToolError, exitCode);
        Assert.Contains("Unexpected argument 'check'", error);
    }

    [Fact]
    public void Run_MissingAssembly_ReturnsToolError()
    {
        var (exitCode, _, error) = Run("verify", "--assembly", "missing.dll");

        Assert.Equal(ModelwrightTool.ToolError, exitCode);
        Assert.Contains("does not exist", error);
    }

    [Fact]
    public void Run_Help_PrintsUsage()
    {
        var (exitCode, output, _) = Run("--help");

        Assert.Equal(ModelwrightTool.Succeeded, exitCode);
        Assert.Contains("Usage: dotnet modelwright <write|verify>", output);
    }

    private static (int ExitCode, string Output, string Error) Run(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exitCode = new ModelwrightTool(output, error, new FakeProcesses(_ => "{}"), Directory.GetCurrentDirectory()).Run(args);
        return (exitCode, output.ToString(), error.ToString());
    }
}

public sealed class FirstTestSetup : IModelwrightSetup
{
    public ModelwrightRunner CreateRunner(string rootDirectory) => new(rootDirectory);
}

public sealed class SecondTestSetup : IModelwrightSetup
{
    public ModelwrightRunner CreateRunner(string rootDirectory) => new(rootDirectory);
}

public abstract class AbstractTestSetup : IModelwrightSetup
{
    public abstract ModelwrightRunner CreateRunner(string rootDirectory);
}

public sealed class ParameterizedTestSetup(string name) : IModelwrightSetup
{
    public ModelwrightRunner CreateRunner(string rootDirectory) => new(Path.Combine(rootDirectory, name));
}

internal sealed class FakeProcesses(Func<string?, string> properties, ProcessResult? buildResult = null) : IProcessRunner
{
    public List<IReadOnlyList<string>> Calls { get; } = [];

    public ProcessResult Run(string fileName, IReadOnlyList<string> arguments, string workingDirectory)
    {
        Calls.Add(arguments);
        if (arguments[0] == "build") return buildResult ?? new ProcessResult(0, "", "");

        var framework = arguments.FirstOrDefault(a => a.StartsWith("-p:TargetFramework=", StringComparison.Ordinal))?["-p:TargetFramework=".Length..];
        return new ProcessResult(0, properties(framework), "");
    }
}

internal sealed class TempDirectory : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("modelwright-").FullName;

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
