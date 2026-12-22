using System;
using System.IO;

namespace Modelwright.Tool;

internal static class Program
{
    private static int Main(string[] args) =>
        new ModelwrightTool(Console.Out, Console.Error, ProcessRunner.Instance, Directory.GetCurrentDirectory()).Run(args);
}
