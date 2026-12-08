using Modelwright;
using Modelwright.Samples.Basic;

// Usage: dotnet run -- [write|verify] [sampleDirectory]
var mode = args.Length > 0 && args[0].Equals("verify", StringComparison.OrdinalIgnoreCase) ? RunMode.Verify : RunMode.Write;
var directory = args.Length > 1 ? args[1] : FindProjectDirectory();

var result = SampleContracts.CreateRunner(directory).Run(mode);
Console.WriteLine(result);
return result.Succeeded ? 0 : 1;

static string FindProjectDirectory()
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        if (dir.GetFiles("Modelwright.Samples.Basic.csproj").Length > 0) return dir.FullName;
    return Directory.GetCurrentDirectory();
}
