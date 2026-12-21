using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using CreationEditor.Avalonia.Services.Asset;
using CreationEditor.Services.Asset;
using CreationEditor.Services.DataSource;
using DynamicData.Binding;
using FluentAvalonia.UI.Controls;
using Mutagen.Bethesda.Assets;
using Mutagen.Bethesda.Plugins.Assets;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.ViewModels.Asset.Picker;

public sealed class AssetLinkPickerVMOptions {
    /// <summary>
    /// Asset types the user can pick from, as <see cref="IAssetType"/> implementations.
    /// Null allows all asset types.
    /// </summary>
    public IEnumerable<Type>? ScopedTypes { get; init; }

    /// <summary>
    /// Which data sources participate in the picker. All data sources in priority order participate if null.
    /// </summary>
    public Func<IDataSource, bool>? DataSourceFilter { get; init; }
}

/// <summary>
/// Backing view model of the <see cref="Views.Asset.Picker.AssetLinkPicker"/>, showing a combined,
/// priority ordered view of the data sources filtered to the scoped asset types.
/// </summary>
public sealed partial class AssetLinkPickerVM : ViewModel {
    private readonly IAssetTreeBuilder _treeBuilder;
    private readonly IAssetTypeService _assetTypeService;
    private readonly AssetLinkPickerVMOptions _options;
    private IAssetTreeSource? _treeSource;

    [Reactive] public partial string? SearchText { get; set; }

    public IObservableCollection<IDataSourceLink> Roots { get; } = new ObservableCollectionExtended<IDataSourceLink>();

    public HierarchicalTreeDataGridSource<IDataSourceLink> TreeSource { get; }

    public AssetLinkPickerVM(
        AssetLinkPickerVMOptions options,
        IAssetTypeService assetTypeService,
        IAssetTreeBuilder treeBuilder,
        IAssetIconService assetIconService) {
        _options = options;
        _assetTypeService = assetTypeService;
        var assetIconService1 = assetIconService;
        _treeBuilder = treeBuilder;

        this.WhenAnyValue(x => x.SearchText)
            .Void()
            .ThrottleMedium()
            .SubscribePrimitives(Refresh)
            .DisposeWith(Disposables);

        TreeSource = new HierarchicalTreeDataGridSource<IDataSourceLink>(Roots) {
            Columns = {
                new HierarchicalExpanderColumn<IDataSourceLink>(
                    new TemplateColumn<IDataSourceLink>(
                        "Name",
                        new FuncDataTemplate<IDataSourceLink>((link, _) => {
                            if (link is null) return null;

                            // Color icons like the asset browser: goldenrod folders, typed icons for known asset types, gray otherwise
                            FAIconElement icon;
                            if (link is DataSourceFileLink) {
                                var assetType = _assetTypeService.GetAssetType(link.DataRelativePath);
                                icon = assetType is null
                                    ? assetIconService1.GetIcon(link.DataRelativePath.Extension)
                                    : assetIconService1.GetIcon(assetType);
                                if (assetType is null) icon.Foreground = Brushes.Gray;
                            } else {
                                icon = assetIconService1.GetIcon(FASymbol.Folder);
                                icon.Foreground = Brushes.Goldenrod;
                            }

                            return new StackPanel {
                                Orientation = Orientation.Horizontal,
                                Spacing = 5,
                                Children = {
                                    icon,
                                    new TextBlock {
                                        Text = link.Name,
                                        VerticalAlignment = VerticalAlignment.Center,
                                        [ToolTip.TipProperty] = link.DataRelativePath.Path,
                                    },
                                },
                            };
                        }),
                        null,
                        new GridLength(1, GridUnitType.Star),
                        new TemplateColumnOptions<IDataSourceLink> {
                            CanUserResizeColumn = true,
                            CanUserSortColumn = true,
                            IsTextSearchEnabled = true,
                            TextSearchValueSelector = link => link.Name,
                            CompareAscending = (x, y) => -(x?.CompareToDirectoriesFirst(y) ?? 0),
                            CompareDescending = (x, y) => x?.CompareToDirectoriesFirst(y) ?? 0,
                        }),
                    x => x is DataSourceDirectoryLink directoryLink ? _treeSource?.GetChildren(directoryLink) ?? [] : [],
                    link => link is DataSourceDirectoryLink),
                new TemplateColumn<IDataSourceLink>(
                    "Source",
                    new FuncDataTemplate<IDataSourceLink>((link, _) => link is null
                        ? null
                        : new TextBlock {
                            Text = link.DataSource.Name,
                            VerticalAlignment = VerticalAlignment.Center,
                            Opacity = 0.7,
                        }),
                    null,
                    new GridLength()),
            },
        };

        Refresh();
    }

    /// <summary>
    /// Rebuilds the tree with the current search text and refreshes the roots.
    /// </summary>
    public void Refresh() {
        _treeSource?.Dispose();
        _treeSource = _treeBuilder.Build(new AssetTreeOptions {
            DataSourceFilter = _options.DataSourceFilter,
            SearchPattern = string.IsNullOrWhiteSpace(SearchText) ? null : $"*{SearchText.Trim()}*",
            FileFilter = IsAllowedAssetType,
            IncludeEmptyDirectories = false,
        });

        Roots.Load(_treeSource.GetRoots());
    }

    /// <summary>
    /// Creates an asset link for the given file, or null when the file is not of a scoped asset type.
    /// </summary>
    public IAssetLink? CreateAssetLink(DataSourceFileLink fileLink) {
        var assetType = _assetTypeService.GetAssetType(fileLink.DataRelativePath);
        if (assetType is null) return null;

        return _assetTypeService.GetAssetLink(fileLink.DataRelativePath, assetType);
    }

    private bool IsAllowedAssetType(DataSourceFileLink fileLink) {
        if (_options.ScopedTypes is null) return true;

        var assetType = _assetTypeService.GetAssetType(fileLink.DataRelativePath);
        return assetType is not null && _options.ScopedTypes.Contains(assetType.GetType());
    }
}
