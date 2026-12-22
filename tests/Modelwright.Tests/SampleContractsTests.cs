using Modelwright.Samples.Basic;

namespace Modelwright.Tests;

/// <summary>
/// The CI pattern in miniature: the committed sample output must match what the profiles generate.
/// Fix a failure by running the sample in write mode and committing the result.
/// </summary>
public class SampleContractsTests
{
    [Fact]
    public void Verify_SampleOutput_IsUpToDate()
    {
        var sampleDirectory = Path.Combine(FindRepositoryRoot(), "samples", "Modelwright.Samples.Basic");

        SampleContracts.CreateRunner(sampleDirectory).Verify().ThrowIfFailed();
    }

    internal static string FindRepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (dir.GetFiles("Modelwright.sln").Length > 0) return dir.FullName;
        throw new InvalidOperationException("Modelwright.sln not found above the test output directory.");
    }
}
