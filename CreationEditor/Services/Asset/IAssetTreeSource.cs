using CreationEditor.Services.DataSource;
using ReactiveUI.Primitives;
namespace CreationEditor.Services.Asset;

/// <summary>
/// A lazily enumerated asset tree over one or more data sources.
/// </summary>
public interface IAssetTreeSource : IDisposable {
    /// <summary>
    /// Returns the root links of the tree, i.e. the children of the data source roots.
    /// </summary>
    IReadOnlyList<IDataSourceLink> GetRoots();

    /// <summary>
    /// Returns the children of the given directory. Results are cached until the tree is refreshed or invalidated.
    /// </summary>
    IEnumerable<IDataSourceLink> GetChildren(DataSourceDirectoryLink directory);

    /// <summary>
    /// Fires when the underlying data sources changed and the tree should be re-read.
    /// </summary>
    IObservable<RxVoid> Changed { get; }

    /// <summary>
    /// Clears all caches and fires <see cref="Changed"/>.
    /// </summary>
    void Refresh();

    /// <summary>
    /// Clears the cached children of the given directory without firing <see cref="Changed"/>.
    /// </summary>
    void InvalidateChildren(string directoryPath);
}
