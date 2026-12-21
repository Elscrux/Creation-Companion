using System.Collections.Concurrent;
using CreationEditor.Services.DataSource;
using Mutagen.Bethesda.Assets;
using Mutagen.Bethesda.Environments.DI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using Serilog;
using SkyRender;
namespace CreationEditor.Avalonia.Services.Viewport.SkyRender;

/// <summary>Forwards SkyRender's log lines to the editor's logger.</summary>
public sealed class RenderLogger(ILogger logger) : IRenderLogger {
    public void LogMessage(string message) {
        logger.Here().Information(message);
    }

    public void LogError(string message) {
        logger.Here().Error(message);
    }

    public void LogError(string message, Exception ex) {
        logger.Here().Error(ex, message);
    }
}

/// <summary>SkyRender's view of the game Data folder: the editor's data directory stands in for it,
/// and its path doubles as the cache token (a new data folder invalidates resolved assets).</summary>
public sealed class EditorDataFolderProvider(IDataDirectoryProvider dataDirectoryProvider) : IDataFolderProvider {
    public string DataFolderPath { get; } = dataDirectoryProvider.Path;
    public object CurrentLoadOrderToken { get; } = dataDirectoryProvider.Path;
}

/// <summary>
/// SkyRender's archive lookups over the editor's data sources: an asset is located in the first
/// archive data source (load order priority) that contains it, and extracted by copying its bytes
/// to disk. Loose files are not handled here — SkyRender checks the Data folder itself.
/// </summary>
public sealed class EditorBsaArchiveProvider : IBsaArchiveProvider {
    private readonly IDataSourceService _dataSourceService;
    private readonly ILogger _logger;
    private readonly ConcurrentDictionary<string, string?> _locateCache = new(StringComparer.OrdinalIgnoreCase);

    public EditorBsaArchiveProvider(IDataSourceService dataSourceService, ILogger logger, MultipleDisposable disposables) {
        _dataSourceService = dataSourceService;
        _logger = logger;

        dataSourceService.DataSourcesChanged
            .SubscribePrimitives(_ => _locateCache.Clear())
            .DisposeWith(disposables);
    }

    public void EnsureAllArchivesOpened() {}

    public bool TryLocateInBsa(string subpath, out string? containingBsaPath) {
        containingBsaPath = _locateCache.GetOrAdd(subpath, Locate);
        return containingBsaPath is not null;
    }

    public bool TryLocateInScopedBsa(string subpath, string folderPath, IReadOnlyList<string> modKeyFileNames, out string? containingBsaPath) =>
        // Scoping (per-plugin archives) is not modelled: the plain load order lookup is used.
        TryLocateInBsa(subpath, out containingBsaPath);

    public bool TryExtractToDisk(string containingBsaPath, string subpath, string destPath, out string? error) {
        error = null;
        var relative = new DataRelativePath(subpath);
        foreach (var source in _dataSourceService.PriorityOrder) {
            if (source is not ArchiveDataSource archive) continue;
            if (!DataRelativePath.PathComparer.Equals(archive.Path, containingBsaPath)) continue;

            var file = archive.ArchiveReader.Files.FirstOrDefault(f => DataRelativePath.PathComparer.Equals(f.Path, relative.Path));
            if (file is null) {
                error = $"'{subpath}' not found in '{containingBsaPath}'";
                return false;
            }

            try {
                var directory = Path.GetDirectoryName(destPath);
                if (!directory.IsNullOrEmpty()) Directory.CreateDirectory(directory);
                using var stream = File.Create(destPath);
                stream.Write(file.GetSpan());
                return true;
            } catch (Exception ex) {
                _logger.Here().Error(ex, "Extracting {SubPath} from {Archive} to {DestPath} failed", subpath, containingBsaPath, destPath);
                error = ex.Message;
                return false;
            }
        }

        error = $"Archive '{containingBsaPath}' is not a known data source";
        return false;
    }

    private string? Locate(string subpath) {
        var relative = new DataRelativePath(subpath);
        foreach (var source in _dataSourceService.PriorityOrder) {
            if (source is not ArchiveDataSource archive) continue;
            if (!archive.FileExists(relative)) continue;

            return archive.Path;
        }
        return null;
    }
}
