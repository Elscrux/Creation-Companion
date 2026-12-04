using System.IO.Abstractions;
using SharpCompress.Common;
using static SharpCompress.Archives.ArchiveExtractor;
namespace CreationEditor.Services.Integrations.Sources;

/// <summary>
/// Extracts downloaded archives (zip, 7z) into a target folder and locates the primary executable
/// within the extracted contents.
/// </summary>
public sealed class ArchiveExtractor(IFileSystem fileSystem) {
    private static readonly string[] ArchiveExtensions = [".zip", ".7z", ".gz", ".tgz"];

    /// <summary>Whether the given file path is a supported archive.</summary>
    public bool IsArchive(string path) {
        var extension = fileSystem.Path.GetExtension(path);
        return ArchiveExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Extracts the archive at <paramref name="archivePath"/> into <paramref name="destinationFolder"/>.
    /// Returns the path to the primary executable found within the extracted contents, or null if none found.
    /// </summary>
    public string? Extract(string archivePath, string destinationFolder) {
        fileSystem.Directory.CreateDirectory(destinationFolder);

        WriteToDirectory(archivePath,
            destinationFolder,
            new ExtractionOptions {
                ExtractFullPath = true,
                Overwrite = true,
            });

        return FindExecutable(destinationFolder);
    }

    /// <summary>
    /// Finds the primary executable within the extracted contents.
    /// Prefers a top-level executable, then searches recursively for the first executable file.
    /// On Unix, archives may contain extension-less binaries, which are matched as a fallback.
    /// </summary>
    private string? FindExecutable(string folder) {
        if (OperatingSystem.IsWindows()) {
            var topLevel = fileSystem.Directory
                .GetFiles(folder, "*.exe", SearchOption.TopDirectoryOnly)
                .FirstOrDefault();

            if (topLevel is not null) return topLevel;

            var recursive = fileSystem.Directory
                .GetFiles(folder, "*.exe", SearchOption.AllDirectories)
                .FirstOrDefault();

            return recursive;
        }

        // On Unix (Linux / macOS), look for extension-less binaries
        return fileSystem.Directory
            .GetFiles(folder, "*", SearchOption.AllDirectories)
            .Where(path => fileSystem.Path.GetExtension(path).IsNullOrEmpty())
            .FirstOrDefault(path => fileSystem.File.Exists(path));
    }
}
