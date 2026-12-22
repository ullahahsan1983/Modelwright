namespace Modelwright;

/// <summary>
/// Entry point for the <c>dotnet modelwright</c> tool: builds the runner with its profiles and emitters.
/// The tool finds every public, non-abstract implementation with a public parameterless constructor in the
/// assembly it loads.
/// </summary>
public interface IModelwrightSetup
{
    /// <summary>Creates the runner; output and snapshot paths are relative to <paramref name="rootDirectory"/>.</summary>
    /// <param name="rootDirectory">The tool's <c>--root</c> (by default the current directory).</param>
    ModelwrightRunner CreateRunner(string rootDirectory);
}
