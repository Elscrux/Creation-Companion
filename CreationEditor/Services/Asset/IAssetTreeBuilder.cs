using CreationEditor.Services.DataSource;
namespace CreationEditor.Services.Asset;

/// <summary>
/// Builds asset tree sources over the data sources of the data source service.
/// </summary>
public interface IAssetTreeBuilder {
    /// <summary>
    /// Builds a tree source with the given options. Nothing is enumerated until the source is used.
    /// </summary>
    IAssetTreeSource Build(AssetTreeOptions options);
}

/// <summary>
/// Options describing the scope and filtering of an asset tree.
/// </summary>
public sealed class AssetTreeOptions {
    /// <summary>
    /// Which data sources participate in the tree. All data sources in priority order participate if null.
    /// A filter selecting a single data source gives a single source view, a null or broader filter
    /// gives a combined view where the highest priority data source wins for duplicate paths.
    /// </summary>
    public Func<IDataSource, bool>? DataSourceFilter { get; init; }

    /// <summary>
    /// Search pattern applied during file enumeration, e.g. "*name*". Null enumerates everything.
    /// </summary>
    public string? SearchPattern { get; init; }

    /// <summary>
    /// Predicate deciding which files are part of the tree.
    /// </summary>
    public Func<DataSourceFileLink, bool>? FileFilter { get; init; }

    /// <summary>
    /// Predicate deciding which directories are part of the tree.
    /// </summary>
    public Func<DataSourceDirectoryLink, bool>? DirectoryFilter { get; init; }

    /// <summary>
    /// Whether directories without any files are included.
    /// </summary>
    public bool IncludeEmptyDirectories { get; init; } = true;

    /// <summary>
    /// Whether files are part of the tree, or only directories.
    /// </summary>
    public bool IncludeFiles { get; init; } = true;
}
