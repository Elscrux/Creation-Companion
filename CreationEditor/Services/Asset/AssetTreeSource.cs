using CreationEditor.Services.DataSource;
using Mutagen.Bethesda.Assets;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
namespace CreationEditor.Services.Asset;

public sealed class AssetTreeSource : IAssetTreeSource {
    private readonly IDataSourceService _dataSourceService;
    private readonly AssetTreeOptions _options;
    private readonly Signal<RxVoid> _changed = new();
    private readonly Dictionary<string, IReadOnlyList<IDataSourceLink>> _childrenCache = [];
    private readonly IDisposable _dataSourceSubscription;
    private IReadOnlyList<IDataSource>? _participatingSources;

    public IObservable<RxVoid> Changed => _changed;

    public AssetTreeSource(IDataSourceService dataSourceService, AssetTreeOptions options) {
        _dataSourceService = dataSourceService;
        _options = options;

        _dataSourceSubscription = dataSourceService.DataSourcesChanged
            .SubscribePrimitives(_ => Refresh());
    }

    public IReadOnlyList<IDataSourceLink> GetRoots() {
        var sources = GetParticipatingSources();
        if (sources.Count == 0) return [];

        var rootDirectory = new DataSourceDirectoryLink(sources[0], string.Empty);
        return [.. GetChildren(rootDirectory)];
    }

    public IEnumerable<IDataSourceLink> GetChildren(DataSourceDirectoryLink directory) {
        var key = directory.DataRelativePath.Path;
        if (_childrenCache.TryGetValue(key, out var cachedChildren)) return cachedChildren;

        var children = EnumerateChildren(directory);
        _childrenCache[key] = children;
        return children;
    }

    public void Refresh() {
        _childrenCache.Clear();
        _participatingSources = null;
        _changed.OnNext(RxVoid.Default);
    }

    public void InvalidateChildren(string directoryPath) {
        _childrenCache.Remove(directoryPath);
    }

    public void Dispose() {
        _dataSourceSubscription.Dispose();
    }

    private IReadOnlyList<IDataSourceLink> EnumerateChildren(DataSourceDirectoryLink directory) {
        var removeChars = directory.DataRelativePath.Path.Length + 1;

        var searchPattern = _options.SearchPattern ?? "*";

        var filteredSegments = new HashSet<string>(EnumerateFiles(directory, searchPattern, true)
            .Where(file => _options.FileFilter?.Invoke(file) ?? true)
            .Select(SelectRelativePath)
            .DistinctBy(segment => segment, DataRelativePath.PathComparer));

        // Also include empty directories if selected
        if (_options.IncludeEmptyDirectories) {
            var emptyDirectories = EnumerateDirectories(directory, false)
                .Where(dir => _options.DirectoryFilter?.Invoke(dir) ?? true)
                .Where(dir => !EnumerateFiles(dir, "*", true).Any())
                .Select(SelectRelativePath)
                .DistinctBy(segment => segment, DataRelativePath.PathComparer);

            filteredSegments.UnionWith(emptyDirectories);
        }

        if (filteredSegments.Count == 0) return [];

        return EnumerateDirectChildren(directory)
            .Where(link => filteredSegments.Contains(SelectRelativePath(link)))
            .ToList();

        string SelectRelativePath(IDataSourceLink link) {
            // Remove common start
            var span = link.DataRelativePath.Path.AsSpan();
            span = span[removeChars..];

            // Check for directory separators and remove everything after the first one (only top level files and directories count)
            var indexOfAny = span.IndexOfAny(directory.FileSystem.Path.DirectorySeparatorChar,
                directory.FileSystem.Path.AltDirectorySeparatorChar);
            if (indexOfAny >= 0) {
                span = span[..indexOfAny];
            }

            return span.ToString();
        }
    }

    private IEnumerable<IDataSourceLink> EnumerateDirectChildren(DataSourceDirectoryLink directory) {
        var directories = EnumerateDirectories(directory, false);
        if (!_options.IncludeFiles) return directories;

        return directories.Concat<IDataSourceLink>(EnumerateFiles(directory, "*", false))
            .OrderBy(link => link, Comparer<IDataSourceLink>.Create((x, y) => x.CompareToDirectoriesFirst(y)))
            .ToList();
    }

    private IEnumerable<DataSourceFileLink> EnumerateFiles(DataSourceDirectoryLink directory, string searchPattern, bool includeSubDirectories) {
        return GetParticipatingSources()
            .SelectMany(source => source.EnumerateFiles(directory.DataRelativePath, searchPattern, includeSubDirectories))
            .DistinctBy(file => file.DataRelativePath.Path, DataRelativePath.PathComparer);
    }

    private IEnumerable<DataSourceDirectoryLink> EnumerateDirectories(DataSourceDirectoryLink directory, bool includeSubDirectories) {
        return GetParticipatingSources()
            .SelectMany(source => source.EnumerateDirectories(directory.DataRelativePath, "*", includeSubDirectories))
            .DistinctBy(directoryLink => directoryLink.DataRelativePath.Path, DataRelativePath.PathComparer);
    }

    private IReadOnlyList<IDataSource> GetParticipatingSources() {
        if (_participatingSources is not null) return _participatingSources;

        var sources = _dataSourceService.PriorityOrder;
        if (_options.DataSourceFilter is not null) {
            sources = sources.Where(_options.DataSourceFilter).ToList();
        }

        _participatingSources = sources;
        return _participatingSources;
    }
}
