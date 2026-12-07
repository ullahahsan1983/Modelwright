using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Modelwright.IO;

/// <summary>File system abstraction used by the runner.</summary>
public interface IFileSystem
{
    /// <summary>Whether the file exists.</summary>
    bool FileExists(string path);

    /// <summary>Reads a file.</summary>
    string ReadAllText(string path);

    /// <summary>Writes a file, creating directories as needed.</summary>
    void WriteAllText(string path, string content);

    /// <summary>Deletes a file.</summary>
    void DeleteFile(string path);

    /// <summary>Files directly inside <paramref name="directory"/> (non-recursive); empty when it does not exist.</summary>
    IEnumerable<string> EnumerateFiles(string directory);
}

/// <summary>The real file system. Files are written as UTF-8 without BOM.</summary>
public sealed class PhysicalFileSystem : IFileSystem
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

    /// <summary>Shared instance.</summary>
    public static PhysicalFileSystem Instance { get; } = new();

    /// <inheritdoc />
    public bool FileExists(string path) => File.Exists(path);

    /// <inheritdoc />
    public string ReadAllText(string path) => File.ReadAllText(path);

    /// <inheritdoc />
    public void WriteAllText(string path, string content)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        File.WriteAllText(path, content, Utf8NoBom);
    }

    /// <inheritdoc />
    public void DeleteFile(string path) => File.Delete(path);

    /// <inheritdoc />
    public IEnumerable<string> EnumerateFiles(string directory) =>
        Directory.Exists(directory) ? Directory.EnumerateFiles(directory) : [];
}

/// <summary>In-memory file system for tests.</summary>
public sealed class InMemoryFileSystem : IFileSystem
{
    private readonly Dictionary<string, string> _files = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>All files keyed by normalized full path.</summary>
    public IReadOnlyDictionary<string, string> Files => _files;

    /// <inheritdoc />
    public bool FileExists(string path) => _files.ContainsKey(Normalize(path));

    /// <inheritdoc />
    public string ReadAllText(string path) =>
        _files.TryGetValue(Normalize(path), out var content) ? content : throw new FileNotFoundException(path);

    /// <inheritdoc />
    public void WriteAllText(string path, string content) => _files[Normalize(path)] = content;

    /// <inheritdoc />
    public void DeleteFile(string path) => _files.Remove(Normalize(path));

    /// <inheritdoc />
    public IEnumerable<string> EnumerateFiles(string directory)
    {
        var dir = Normalize(directory).TrimEnd(Path.DirectorySeparatorChar);
        return _files.Keys.Where(k => string.Equals(Path.GetDirectoryName(k), dir, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private static string Normalize(string path) => Path.GetFullPath(path);
}
