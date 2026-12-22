namespace Modelwright.Samples.Basic;

/// <summary>Entry point for <c>dotnet modelwright write|verify</c> (run with <c>--root</c> set to the sample directory).</summary>
public sealed class SampleSetup : IModelwrightSetup
{
    public ModelwrightRunner CreateRunner(string rootDirectory) => SampleContracts.CreateRunner(rootDirectory);
}
