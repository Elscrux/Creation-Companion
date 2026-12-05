using System.ComponentModel;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Templates;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using CreationEditor.Avalonia;
using CreationEditor.Avalonia.Constants;
using CreationEditor.Avalonia.Services.Actions;
using CreationEditor.Avalonia.Services.Asset;
using CreationEditor.Avalonia.Services.Avalonia;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Avalonia.ViewModels.Asset.Browser;
using CreationEditor.Avalonia.ViewModels.DataSource;
using CreationEditor.Avalonia.ViewModels.Setting.AssetBrowser;
using CreationEditor.Avalonia.Views.Asset.Browser;
using CreationEditor.Resources.Comparer;
using CreationEditor.Services.Asset;
using CreationEditor.Services.DataSource;
using CreationEditor.Services.Filter;
using CreationEditor.Services.Integrations.Textures;
using CreationEditor.Services.Mutagen.References;
using CreationEditor.Services.Settings;
using DynamicData.Binding;
using FluentAvalonia.UI.Controls;
using Mutagen.Bethesda.Assets;
using Mutagen.Bethesda.Plugins.Assets;
using Mutagen.Bethesda.Skyrim.Assets;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Extensions;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Skyrim.Avalonia.ViewModels.Asset.Browser;

public sealed partial class AssetBrowserVM : ViewModel, IAssetBrowserVM {
    private readonly IContextMenuProvider _contextMenuProvider;
    private readonly IMainWindowProvider _mainWindowProvider;
    private readonly IIgnoredDirectoriesProvider _ignoredDirectoriesProvider;
    private readonly ISearchFilter _searchFilter;
    private readonly IDataSourceWatcherProvider _dataSourceWatcherProvider;
    private readonly ITextureInfoService _textureInfoService;
    private DataSourceDirectoryLink _rootDirectory = null!;

    private readonly Dictionary<string, IReadOnlyList<IDataSourceLink>> _filteredFileSystemChildrenCache = [];
    private readonly IReferenceService _referenceService;

    public IObservableCollection<IDataSourceLink> RootItems { get; } = new ObservableCollectionExtended<IDataSourceLink>();

    public SingleDataSourcePickerVM DataSourcePickerVM { get; }
    public IDataSourceService DataSourceService { get; }
    public IAssetContextActionsProvider AssetContextActionsProvider { get; }
    public IGenericContextActionsProvider GenericContextActionsProvider { get; }
    public IAssetTypeService AssetTypeService { get; }
    public IAssetIconService AssetIconService { get; }

    [Reactive] public partial string SearchText { get; set; } = string.Empty;
    [Reactive] public partial bool ShowEmptyDirectories { get; set; } = true;
    [Reactive] public partial bool ShowIgnoredDirectories { get; set; } = false;

    [Reactive] public partial bool ShowReferencedFiles { get; set; } = true;
    [Reactive] public partial bool ShowOrphanedFiles { get; set; } = true;
    [Reactive] public partial bool ShowOtherFiles { get; set; } = true;
    [Reactive] public partial bool ShowOnlyMissingLinks { get; set; } = false;

    [Reactive] public partial bool ShowTextures { get; set; } = true;
    [Reactive] public partial TextureFormatFilter TextureFormatFilter { get; set; } = TextureFormatFilter.All;
    [Reactive] public partial double TextureMinWidth { get; set; } = double.NaN;
    [Reactive] public partial double TextureMaxWidth { get; set; } = double.NaN;
    [Reactive] public partial double TextureMinHeight { get; set; } = double.NaN;
    [Reactive] public partial double TextureMaxHeight { get; set; } = double.NaN;
    [Reactive] public partial bool HasTextureFilters { get; set; }
    [Reactive] public partial bool IsBusyFilteringTextures { get; set; } = false;
    [Reactive] public partial bool ShowModels { get; set; } = true;
    [Reactive] public partial bool ShowScriptSources { get; set; } = true;
    [Reactive] public partial bool ShowScripts { get; set; } = true;
    [Reactive] public partial bool ShowSounds { get; set; } = true;
    [Reactive] public partial bool ShowMusic { get; set; } = true;
    [Reactive] public partial bool ShowBehaviors { get; set; } = true;
    [Reactive] public partial bool ShowBodyTextures { get; set; } = true;
    [Reactive] public partial bool ShowDeformedModels { get; set; } = true;
    [Reactive] public partial bool ShowInterfaces { get; set; } = true;
    [Reactive] public partial bool ShowSeq { get; set; } = true;
    [Reactive] public partial bool ShowTranslations { get; set; } = true;
    public ReactiveCommand<RxVoid, RxVoid> UndoCommand { get; }
    public ReactiveCommand<RxVoid, RxVoid> RedoCommand { get; }

    [Reactive] public partial bool IsBusyLoadingAssets { get; set; } = true;
    [Reactive] public partial bool IsBusyLoadingReferences { get; set; } = true;

    public HierarchicalTreeDataGridSource<IDataSourceLink> AssetTreeSource { get; }

    public AssetBrowserVM(
        Func<SingleDataSourcePickerVMOptions, SingleDataSourcePickerVM> dataSourcePickerVMFactory,
        IContextMenuProvider contextMenuProvider,
        IMainWindowProvider mainWindowProvider,
        IDataSourceWatcherProvider dataSourceWatcherProvider,
        IDataSourceService dataSourceService,
        IReferenceService referenceService,
        IAssetController assetController,
        IAssetTypeService assetTypeService,
        IAssetIconService assetIconService,
        IModelService modelService,
        IIgnoredDirectoriesProvider ignoredDirectoriesProvider,
        ISearchFilter searchFilter,
        ITextureInfoService textureInfoService,
        ISettingProvider settingProvider,
        IAssetContextActionsProvider assetContextActionsProvider,
        IGenericContextActionsProvider genericContextActionsProvider) {
        DataSourceService = dataSourceService;
        DataSourcePickerVM = dataSourcePickerVMFactory(new SingleDataSourcePickerVMOptions { DefaultValueFilter = d => !d.IsReadOnly });
        _contextMenuProvider = contextMenuProvider;
        _mainWindowProvider = mainWindowProvider;
        _referenceService = referenceService;
        AssetTypeService = assetTypeService;
        AssetIconService = assetIconService;
        _ignoredDirectoriesProvider = ignoredDirectoriesProvider;
        _searchFilter = searchFilter;
        _dataSourceWatcherProvider = dataSourceWatcherProvider;
        _textureInfoService = textureInfoService;
        AssetContextActionsProvider = assetContextActionsProvider;
        GenericContextActionsProvider = genericContextActionsProvider;

        // Apply default filter visibility from the asset browser settings
        var assetBrowserSetting = settingProvider.Settings
            .OfType<AssetBrowserSettingVM>()
            .FirstOrDefault()
            ?.Setting;
        if (assetBrowserSetting is not null) {
            ShowReferencedFiles = assetBrowserSetting.ShowReferencedFiles;
            ShowOrphanedFiles = assetBrowserSetting.ShowOrphanedFiles;
            ShowOtherFiles = assetBrowserSetting.ShowOtherFiles;
            ShowEmptyDirectories = assetBrowserSetting.ShowEmptyDirectories;
            ShowIgnoredDirectories = assetBrowserSetting.ShowIgnoredDirectories;
        }

        AssetTreeSource = new HierarchicalTreeDataGridSource<IDataSourceLink>(RootItems) {
            Columns = {
                new HierarchicalExpanderColumn<IDataSourceLink>(
                    new TemplateColumn<IDataSourceLink>(
                        "Name",
                        new FuncDataTemplate<IDataSourceLink>((asset, _) => {
                            if (asset is null) return null;

                            // Name
                            var textBlock = new TextBlock {
                                Text = asset.Name,
                                [ToolTip.TipProperty] = asset.DataRelativePath.Path,
                                VerticalAlignment = VerticalAlignment.Center,
                            };

                            if (asset.DataSource.IsReadOnly) {
                                textBlock.Foreground = Brushes.Gray;
                            }

                            // Icon
                            FAIconElement icon;
                            if (asset is DataSourceFileLink) {
                                var assetType = AssetTypeService.GetAssetType(asset.DataRelativePath);
                                icon = assetType is null
                                    ? AssetIconService.GetIcon(asset.DataRelativePath.Extension)
                                    : AssetIconService.GetIcon(assetType);

                                if (assetType is not null
                                 && AssetTypeService.GetAssetLink(asset.DataRelativePath, assetType) is {} assetLink
                                 && _referenceService.GetReferencedAsset(assetLink, out var referencedAsset) is {} disposable) {
                                    icon[!FAIconElement.ForegroundProperty] = referencedAsset.ReferenceCount
                                        .Select(c => StandardBrushes.GetStatusBrush(c > 0))
                                        .ToBinding();
                                    icon.Unloaded += OnSymbolIconOnUnloaded;

                                    void OnSymbolIconOnUnloaded(object? sender, RoutedEventArgs e) {
                                        disposable.Dispose();
                                        icon.Unloaded -= OnSymbolIconOnUnloaded;
                                    }
                                } else {
                                    icon.Foreground = Brushes.Gray;
                                }
                            } else {
                                icon = AssetIconService.GetIcon(FASymbol.Folder);
                                icon.Foreground = Brushes.Goldenrod;
                            }

                            return new StackPanel {
                                Orientation = Orientation.Horizontal,
                                Spacing = 5,
                                Children = {
                                    icon,
                                    textBlock,
                                },
                            };
                        }),
                        null,
                        new GridLength(),
                        new TemplateColumnOptions<IDataSourceLink> {
                            CanUserResizeColumn = true,
                            CanUserSortColumn = true,
                            IsTextSearchEnabled = true,
                            TextSearchValueSelector = asset => asset.Name,
                            CompareAscending = (x, y) => {
                                var checkNull = ObjectComparers.CheckNull(x, y);
                                return -(checkNull ?? x!.CompareToDirectoriesFirst(y));
                            },
                            CompareDescending = (x, y) => {
                                var checkNull = ObjectComparers.CheckNull(x, y);
                                return checkNull ?? x!.CompareToDirectoriesFirst(y);
                            },
                        }),
                    x => x is DataSourceDirectoryLink directoryLink ? GetFilteredFileSystemChildren(directoryLink) : [],
                    link => link is DataSourceDirectoryLink),
                new TemplateColumn<IDataSourceLink>(
                    "References",
                    new FuncDataTemplate<IDataSourceLink>((asset, _) => {
                        if (asset is null) return null;

                        var assetLink = AssetTypeService.GetAssetLink(asset.DataRelativePath);
                        if (assetLink is null) return null;

                        var referenceCount = _referenceService.GetReferenceCount(assetLink);
                        return new TextBlock { Text = referenceCount.ToString(), VerticalAlignment = VerticalAlignment.Center };
                    }),
                    null,
                    new GridLength(),
                    new TemplateColumnOptions<IDataSourceLink> {
                        CanUserResizeColumn = true,
                        CanUserSortColumn = true,
                        CompareAscending = CompareReferenceCount,
                        CompareDescending = (x, y) => -CompareReferenceCount(x, y),
                    }),
                new TemplateColumn<IDataSourceLink>(
                    "Flags",
                    new FuncDataTemplate<IDataSourceLink>((asset, n) => {
                        if (asset is not DataSourceFileLink fileLink) return null;

                        var assetLink = AssetTypeService.GetAssetLink(fileLink.DataRelativePath);
                        if (assetLink is null) return null;

                        var missingLinks = GetMissingLinks(fileLink, assetLink).ToArray();
                        var stackPanel = new StackPanel { Orientation = Orientation.Horizontal };

                        // Texture info icon
                        if (asset is DataSourceFileLink textureLink
                         && _textureInfoService.Provider is not null
                         && AssetTypeService.GetAssetType(textureLink.DataRelativePath) is SkyrimTextureAssetType or SkyrimBodyTextureAssetType) {
                            var infoIcon = new FASymbolIcon {
                                Symbol = FASymbol.Help,
                                Foreground = Brushes.Gray,
                                VerticalAlignment = VerticalAlignment.Center,
                                [ToolTip.TipProperty] = "Loading texture info...",
                            };
                            _ = LoadTextureInfoTooltip(textureLink, infoIcon);
                            stackPanel.Children.Add(infoIcon);
                        }

                        if (missingLinks.Length > 0) {
                            stackPanel.Children.Add(CreateMissingLinksButton(fileLink, missingLinks));
                        }

                        if (assetLink.Type == SkyrimModelAssetType.Instance) {
                            if (modelService.HasCollision(fileLink)) {
                                // For models, we show the missing links in a tooltip
                                stackPanel.Children.Add(
                                    new FAFontIcon {
                                        Glyph = "⟟",
                                        VerticalAlignment = VerticalAlignment.Center,
                                        [ToolTip.TipProperty] = "Has Collision",
                                    }
                                );
                            }

                            var misalignedPaths = modelService.GetMisalignedPaths(fileLink).ToList();
                            if (misalignedPaths.Count > 0) {
                                // For models, we show the misaligned paths in a tooltip
                                stackPanel.Children.Add(
                                    new FAFontIcon {
                                        Glyph = "⚠️",
                                        VerticalAlignment = VerticalAlignment.Center,
                                        [ToolTip.TipProperty] = "Has Misaligned Paths:\n" + string.Join('\n', misalignedPaths),
                                    }
                                );
                            }
                        }

                        return stackPanel;
                    })),
            },
        };

        _referenceService.IsLoading
            .ObserveOnGui()
            .SubscribePrimitives(loadingReferences => IsBusyLoadingReferences = loadingReferences)
            .DisposeWith(Disposables);

        var configChanged = this.WhenAnyValue(x => x.ShowTextures)
            .CombineLatest(
                this.WhenAnyValue(x => x.ShowModels),
                this.WhenAnyValue(x => x.ShowScriptSources),
                this.WhenAnyValue(x => x.ShowScripts),
                this.WhenAnyValue(x => x.ShowSounds),
                this.WhenAnyValue(x => x.ShowMusic),
                this.WhenAnyValue(x => x.ShowBehaviors),
                this.WhenAnyValue(x => x.ShowBodyTextures),
                this.WhenAnyValue(x => x.ShowDeformedModels),
                this.WhenAnyValue(x => x.ShowInterfaces),
                this.WhenAnyValue(x => x.ShowSeq),
                this.WhenAnyValue(x => x.ShowTranslations),
                this.WhenAnyValue(x => x.ShowEmptyDirectories))
            .CombineLatest(
                this.WhenAnyValue(x => x.ShowIgnoredDirectories),
                this.WhenAnyValue(x => x.ShowReferencedFiles),
                this.WhenAnyValue(x => x.ShowOrphanedFiles),
                this.WhenAnyValue(x => x.ShowOtherFiles),
                this.WhenAnyValue(x => x.ShowOnlyMissingLinks),
                this.WhenAnyValue(x => x.SearchText))
            .Void()
            .Publish()
            .RefCount();

        configChanged
            .ThrottleMedium()
            .ObserveOnGui()
            .SubscribePrimitives(Tree_UpdateAll)
            .DisposeWith(Disposables);

        // Texture filter changes also refresh the tree
        this.WhenAnyValue(x => x.TextureFormatFilter)
            .CombineLatest(
                this.WhenAnyValue(x => x.TextureMinWidth),
                this.WhenAnyValue(x => x.TextureMaxWidth),
                this.WhenAnyValue(x => x.TextureMinHeight),
                this.WhenAnyValue(x => x.TextureMaxHeight))
            .ThrottleMedium()
            .ObserveOnGui()
            .Skip(1) // Skip the initial value to avoid unnecessary refresh on startup
            .SubscribePrimitives(Tree_UpdateAll)
            .DisposeWith(Disposables);

        DataSourcePickerVM.SelectedDataSourceChanged
            .SubscribePrimitives(SetupDataSourceWatcher)
            .DisposeWith(Disposables);

        _textureInfoService.ProviderChanged
            .ObserveOnGui()
            .SubscribePrimitives(Tree_UpdateAll)
            .DisposeWith(Disposables);

        this.WhenAnyValue(
                x => x.TextureFormatFilter,
                x => x.TextureMinWidth,
                x => x.TextureMaxWidth,
                x => x.TextureMinHeight,
                x => x.TextureMaxHeight,
                (format, minWidth, maxWidth, minHeight, maxHeight) => format != TextureFormatFilter.All
                 || !double.IsNaN(minWidth) || !double.IsNaN(maxWidth)
                 || !double.IsNaN(minHeight) || !double.IsNaN(maxHeight))
            .SubscribePrimitives(hasFilters => HasTextureFilters = hasFilters)
            .DisposeWith(Disposables);

        // Fill the texture info cache in the background when texture filters are in use
        this.WhenAnyValue(x => x.HasTextureFilters)
            .CombineLatest(DataSourcePickerVM.SelectedDataSourceChanged, (hasFilters, _) => hasFilters)
            .CombineLatest(_textureInfoService.ProviderChanged.Void().StartWith(RxVoid.Default), (hasFilters, _) => hasFilters)
            .Where(hasFilters => hasFilters)
            .ThrottleMedium()
            .SubscribeAsync(_ => PrefetchTextureInfo())
            .DisposeWith(Disposables);

        UndoCommand = ReactiveCommand.Create(assetController.Undo);
        RedoCommand = ReactiveCommand.Create(assetController.Redo);
    }

    [ReactiveCommand]
    private void ClearTextureFilters() {
        TextureFormatFilter = TextureFormatFilter.All;
        TextureMinWidth = double.NaN;
        TextureMaxWidth = double.NaN;
        TextureMinHeight = double.NaN;
        TextureMaxHeight = double.NaN;
    }

    private bool PassesTextureFilter(DataSourceFileLink fileLink) {
        if (!HasTextureFilters) return true;

        // Only consult the cache here, fetching runs on the UI thread.
        // Missing entries are filled in by the background prefetch, which refreshes the tree afterwards.
        var result = _textureInfoService.GetCached(fileLink);
        if (!result.HasValue) return false;

        if (TextureFormatFilter != TextureFormatFilter.All
         && !string.Equals(result.Value.FormatName, TextureFormatFilter.ToString(), StringComparison.OrdinalIgnoreCase)
         && (TextureFormatFilter != TextureFormatFilter.Other || AssetBrowser.TextureFormats.Any(f => f.ToString() == result.Value.FormatName))) {
            return false;
        }

        if (!double.IsNaN(TextureMinWidth) && result.Value.Width < TextureMinWidth) return false;
        if (!double.IsNaN(TextureMaxWidth) && result.Value.Width > TextureMaxWidth) return false;
        if (!double.IsNaN(TextureMinHeight) && result.Value.Height < TextureMinHeight) return false;
        if (!double.IsNaN(TextureMaxHeight) && result.Value.Height > TextureMaxHeight) return false;

        return true;
    }

    private async ValueTask PrefetchTextureInfo() {
        if (!HasTextureFilters || _textureInfoService.Provider is null || DataSourcePickerVM.SelectedDataSource is not FileSystemDataSource) return;

        IsBusyFilteringTextures = true;
        try {
            await _textureInfoService.Prefetch(DataSourcePickerVM.SelectedDataSource);
        } finally {
            IsBusyFilteringTextures = false;
        }

        Dispatcher.UIThread.Post(Tree_UpdateAll);
    }

    private void SetupDataSourceWatcher(IDataSource? dataSource) {
        if (dataSource is null) return;

        if (!dataSource.IsReadOnly) {
            var watcher = _dataSourceWatcherProvider.GetWatcher(dataSource);
            watcher.Created
                .ObserveOnGui()
                .Where(x => Equals(x.DataSource, DataSourcePickerVM.SelectedDataSource))
                .SubscribePrimitives(Tree_AddLink)
                .DisposeWith(Disposables);
            watcher.Deleted
                .ObserveOnGui()
                .Where(x => Equals(x.DataSource, DataSourcePickerVM.SelectedDataSource))
                .SubscribePrimitives(Tree_RemoveLink)
                .DisposeWith(Disposables);
            watcher.Renamed
                .ObserveOnGui()
                .Where(x =>
                    Equals(x.Old.DataSource, DataSourcePickerVM.SelectedDataSource)
                 || Equals(x.New.DataSource, DataSourcePickerVM.SelectedDataSource))
                .SubscribePrimitives(Tree_RenameLink)
                .DisposeWith(Disposables);
            watcher.ChangedFile
                .ObserveOnGui()
                .Where(x => Equals(x.DataSource, DataSourcePickerVM.SelectedDataSource))
                .SubscribePrimitives(Tree_UpdateFileLink)
                .DisposeWith(Disposables);
        }

        Dispatcher.UIThread.Post(() => {
            IsBusyLoadingAssets = true;
            _rootDirectory = new DataSourceDirectoryLink(dataSource, string.Empty);
            RootItems.LoadOptimized(GetAllRootItems());
            AssetTreeSource.RowSelection!.SingleSelect = false;
            AssetTreeSource.SortBy(AssetTreeSource.Columns[0], ListSortDirection.Descending);
            IsBusyLoadingAssets = false;
            Tree_UpdateAll();
        });
    }

    private IEnumerable<string> GetMissingLinks(DataSourceFileLink fileLink, IAssetLinkGetter assetLink) {
        if (assetLink.AssetTypeInstance != SkyrimModelAssetType.Instance) return [];

        // Missing Assets - todo move this to (nif/file) analyzer system which we can hook into here
        return _referenceService.GetAssetLinks(fileLink)
            .Select(link => {
                // Return null if the file exists or is an alias, otherwise return the path
                var existingLinkOrAlias = DataSourceService.FileExistsOrAlias(link.DataRelativePath)?.Path;
                if (existingLinkOrAlias is not null) return null;

                return link;
            })
            .WhereNotNull()
            .Select(link => link.DataRelativePath.Path)
            .Concat(_referenceService.GetMissingRecordLinks(fileLink));
    }

    private Button CreateMissingLinksButton(DataSourceFileLink fileLink, string[] missingLinks) {
        var itemsPanel = new StackPanel { Spacing = 2 };
        foreach (var missingLink in missingLinks) {
            itemsPanel.Children.Add(CreateMissingLinkItem(fileLink, missingLink));
        }

        var flyout = new Flyout {
            Content = new ScrollViewer {
                MaxHeight = 400,
                Content = itemsPanel,
            },
        };

        var button = new Button {
            Content = new FASymbolIcon {
                Symbol = FASymbol.ImportantFilled,
                Foreground = StandardBrushes.InvalidBrush,
                VerticalAlignment = VerticalAlignment.Center,
            },
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            Flyout = flyout,
        };

        flyout.ShowOnHover(button);

        return button;
    }

    private Button CreateMissingLinkItem(DataSourceFileLink fileLink, string missingLink) {
        var button = new Button {
            Content = missingLink,
            FontSize = 12,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = StandardBrushes.TextBrush,
            Padding = new Thickness(0, 2, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Command = ReactiveCommand.Create<string?>(CopyToClipboard),
            CommandParameter = missingLink,
            [ToolTip.TipProperty] = "Click to copy - Right click for actions",
        };

        // Record links like "Sound: XYZ" are not file paths and have no asset context actions
        if (AssetTypeService.GetAssetType(new DataRelativePath(missingLink)) is null) return button;

        var dataSourceFileLink = new DataSourceFileLink(fileLink.DataSource, new DataRelativePath(missingLink));
        var assetLink = AssetTypeService.GetAssetLink(dataSourceFileLink.DataRelativePath);
        IReferencedAsset? referencedAsset;
        if (assetLink is not null) {
            using var _ = _referenceService.GetReferencedAsset(assetLink, out referencedAsset);
        } else {
            referencedAsset = null;
        }

        var context = new SelectedListContext([], [new AssetContext(dataSourceFileLink, referencedAsset)]);
        button.ContextFlyout = new MenuFlyout { ItemsSource = _contextMenuProvider.GetMenuItems(context).ToList() };

        return button;
    }

    private void CopyToClipboard(string? text) {
        if (text is null) return;

        var clipboard = _mainWindowProvider.Current is {} mainWindow ? TopLevel.GetTopLevel(mainWindow)?.Clipboard : null;
        clipboard?.SetTextAsync(text);
    }

    private HierarchicalRow<IDataSourceLink>? FindParentRow(IDataSourceLink fileLink) {
        var parentPath = fileLink.ParentDirectory?.DataRelativePath;
        return AssetTreeSource.Rows
            .OfType<HierarchicalRow<IDataSourceLink>>()
            .FirstOrDefault(row => row.Model.DataRelativePath == parentPath);
    }

    private IEnumerable<IDataSourceLink> GetAllRootItems() {
        return _rootDirectory
            .EnumerateAllLinks(false)
            .Where(dir => ShowIgnoredDirectories || !_ignoredDirectoriesProvider.IsIgnored(dir.DataRelativePath));
    }

    public async Task Drop(DataSourceDirectoryLink dstDirectory, IEnumerable<IDataSourceLink> draggedLinks) {
        await AssetContextActionsProvider.MoveAssets(dstDirectory, draggedLinks.ToArray());
    }

    public IEnumerable<Control> GetContextMenuItems(IEnumerable<IDataSourceLink> assets) {
        var assetContexts = assets
            .Select(dataSourceLink => {
                var assetLink = AssetTypeService.GetAssetLink(dataSourceLink.DataRelativePath);
                IReferencedAsset? referencedAsset;
                if (assetLink is not null) {
                    using var _ = _referenceService.GetReferencedAsset(assetLink, out referencedAsset);
                } else {
                    referencedAsset = null;
                }

                return new AssetContext(dataSourceLink, referencedAsset);
            })
            .ToArray();

        var context = new SelectedListContext([], assetContexts);
        return _contextMenuProvider.GetMenuItems(context);
    }

    [ReactiveCommand]
    private void MoveToPath(DataRelativePath path) {
        var pathIndices = new IndexPath();
        IDataSourceLink? currentNode;
        var items = AssetTreeSource.Items.ToList();
        do {
            currentNode = items.Find(a => path.Path.StartsWith(a.DataRelativePath.Path, DataRelativePath.PathComparison));
            if (currentNode is null) break;

            pathIndices = pathIndices.Append(items.IndexOf(currentNode));
            if (currentNode is DataSourceDirectoryLink directoryLink) {
                items = directoryLink.EnumerateAllLinks(false).ToList();
            } else {
                break;
            }
        }
        while (!currentNode.DataRelativePath.Equals(path));

        var indexPathPart = new IndexPath();
        foreach (var pathIndex in pathIndices.SkipLast(1)) {
            indexPathPart = indexPathPart.Append(pathIndex);

            var rowIndex = AssetTreeSource.Rows.ModelIndexToRowIndex(indexPathPart);
            if (AssetTreeSource.Rows[rowIndex] is HierarchicalRow<IDataSourceLink> hierarchicalRow) {
                hierarchicalRow.IsExpanded = true;
            } else {
                break;
            }
        }

        AssetTreeSource.RowSelection!.Clear();
        AssetTreeSource.RowSelection.Select(pathIndices);
    }

    public IAssetLinkGetter? GetAssetLink(IDataSourceLink fileLink) => AssetTypeService.GetAssetLink(fileLink.DataRelativePath);

    private async Task LoadTextureInfoTooltip(DataSourceFileLink fileLink, FASymbolIcon infoIcon) {
        var result = await _textureInfoService.GetTextureInfo(fileLink);

        Dispatcher.UIThread.Post(() => {
            infoIcon[ToolTip.TipProperty] = result.HasValue
                ? FormatTextureInfo(result.Value)
                : "No texture info provider configured";
        });
    }

    private static string FormatTextureInfo(TextureInfo result) => $"Width: {result.Width}\n"
      + $"Height: {result.Height}\n"
      + $"Format: {result.FormatName}\n"
      + $"Mip Levels: {result.MipCount}";

    private string SearchTextPattern() {
        // Surround with * and remove invalid chars
        return '*' + DataSourcePickerVM.SelectedDataSource?.FileSystem.Path.GetInvalidPathChars()
            .Aggregate(SearchText, (current, c) => current.Replace(c.ToString(), string.Empty))
            .Trim() + '*';
    }

    private IEnumerable<IDataSourceLink> GetFilteredFileSystemChildren(DataSourceDirectoryLink directory) {
        if (_filteredFileSystemChildrenCache.TryGetValue(directory.DataRelativePath.Path, out var cachedChildren)) return cachedChildren;

        var removeChars = directory.DataRelativePath.Path.Length + 1;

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

        var filteredLinks = directory
            .EnumerateFileLinks(SearchTextPattern(), true)
            .Where(FilterLink)
            .Select(SelectRelativePath)
            .DistinctBy(x => x, DataRelativePath.PathComparer)
            .ToHashSet();

        // Also include empty directories if selected
        if (ShowEmptyDirectories) {
            var filteredDirectories = directory
                .EnumerateDirectoryLinks(false)
                .Where(dir => ShowIgnoredDirectories || !_ignoredDirectoriesProvider.IsIgnored(dir.DataRelativePath))
                .Where(link => !link.EnumerateFileLinks(true).Any())
                .Select(SelectRelativePath)
                .DistinctBy(x => x, DataRelativePath.PathComparer);

            filteredLinks.AddRange(filteredDirectories);
        }

        if (filteredLinks.Count == 0) return [];

        var filteredFileSystemChildren = GetAllFileSystemChildren(directory)
            .Where(link => {
                // Remove common start
                var span = link.DataRelativePath.Path.AsSpan();
                span = span[removeChars..];
                return filteredLinks.Contains(span.ToString());
            })
            .ToList();

        // Cache the filtered children for performance
        _filteredFileSystemChildrenCache[directory.DataRelativePath.Path] = filteredFileSystemChildren;

        return filteredFileSystemChildren;
    }

    private bool SearchAndFilterFile(DataSourceFileLink fileLink) => _searchFilter.Filter(fileLink.DataRelativePath.Path, SearchTextPattern()) && FilterLink(fileLink);

    private bool SearchAndFilterDirectory(DataSourceDirectoryLink directoryLink) =>
        (ShowIgnoredDirectories || !_ignoredDirectoriesProvider.IsIgnored(directoryLink.DataRelativePath))
     && (ShowEmptyDirectories || GetFilteredFileSystemChildren(directoryLink).Any());

    private bool FilterLink(DataSourceFileLink fileLink) {
        if (_ignoredDirectoriesProvider.IsIgnored(fileLink.DataRelativePath)) return false;

        var assetLink = AssetTypeService.GetAssetLink(fileLink.DataRelativePath);
        if (assetLink is not null) {
            switch (assetLink.Type) {
                case SkyrimBehaviorAssetType:
                    if (!ShowBehaviors) return false;

                    break;
                case SkyrimBodyTextureAssetType:
                    if (!ShowBodyTextures) return false;
                    if (!PassesTextureFilter(fileLink)) return false;

                    break;
                case SkyrimDeformedModelAssetType:
                    if (!ShowDeformedModels) return false;

                    break;
                case SkyrimInterfaceAssetType:
                    if (!ShowInterfaces) return false;

                    break;
                case SkyrimModelAssetType:
                    if (!ShowModels) return false;

                    break;
                case SkyrimMusicAssetType:
                    if (!ShowMusic) return false;

                    break;
                case SkyrimScriptCompiledAssetType:
                    if (!ShowScripts) return false;

                    break;
                case SkyrimScriptSourceAssetType:
                    if (!ShowScriptSources) return false;

                    break;
                case SkyrimSeqAssetType:
                    if (!ShowSeq) return false;

                    break;
                case SkyrimSoundAssetType:
                    if (!ShowSounds) return false;

                    break;
                case SkyrimTextureAssetType:
                    if (!ShowTextures) return false;
                    if (!PassesTextureFilter(fileLink)) return false;

                    break;
                case SkyrimTranslationAssetType:
                    if (!ShowTranslations) return false;

                    break;
            }

            var hasReferences = _referenceService.GetAssetReferences(assetLink).Any()
             || _referenceService.GetRecordReferences(assetLink).Any();

            if (hasReferences) {
                if (!ShowReferencedFiles) {
                    return false;
                }
            } else {
                if (!ShowOrphanedFiles) {
                    return false;
                }
            }

            if (ShowOnlyMissingLinks && !HasMissingLinks(fileLink, assetLink)) {
                return false;
            }
        } else {
            if (!ShowOtherFiles) {
                return false;
            }
        }

        return true;
    }

    private bool HasMissingLinks(DataSourceFileLink fileLink, IAssetLinkGetter assetLink) => GetMissingLinks(fileLink, assetLink).Any();

    private static IEnumerable<IDataSourceLink> GetAllFileSystemChildren(DataSourceDirectoryLink directory) => directory.EnumerateDirectoryLinks(false)
        .Concat<IDataSourceLink>(directory.EnumerateFileLinks(false));

    private void UpdateRow(HierarchicalRow<IDataSourceLink> parentRow) {
        var currentlyExpandedRows = AssetTreeSource.Rows.OfType<IExpander>().Where(x => x.IsExpanded).Cast<IRow>().ToArray();

        ExpandMethod.Invoke(parentRow, null);

        foreach (var currentlyExpandedRow in currentlyExpandedRows) {
            var foundRow = AssetTreeSource.Rows.OfType<IRow>().FirstOrDefault(row => Equals(row.Model, currentlyExpandedRow.Model));
            if (foundRow is IExpander expander) {
                expander.IsExpanded = true;
            }
        }
    }

    private static Type RowType => typeof(HierarchicalRow<IDataSourceLink>);
    private static MethodInfo ExpandMethod => RowType.GetMethod("Expand", BindingFlags.Instance | BindingFlags.NonPublic)
     ?? throw new InvalidOperationException("Could not find Expand method.");

    private void Tree_AddLink(IDataSourceLink link) {
        switch (link) {
            case DataSourceFileLink fileLink:
                if (!FilterLink(fileLink)) return;

                break;
            case DataSourceDirectoryLink directoryLink:
                if (!SearchAndFilterDirectory(directoryLink)) return;

                break;
        }

        var parentRow = FindParentRow(link);
        if (parentRow?.Children is null) return;

        _filteredFileSystemChildrenCache.Remove(parentRow.Model.DataRelativePath.Path);
        _filteredFileSystemChildrenCache.Remove(link.DataRelativePath.Path);

        UpdateRow(parentRow);
    }

    private void Tree_RemoveLink(IDataSourceLink link) {
        var parentRow = FindParentRow(link);
        if (parentRow?.Children is null) return;

        _filteredFileSystemChildrenCache.Remove(parentRow.Model.DataRelativePath.Path);
        _filteredFileSystemChildrenCache.Remove(link.DataRelativePath.Path);

        UpdateRow(parentRow);
    }

    private void Tree_RenameLink(IUpdate<IDataSourceLink> rename) {
        Tree_RemoveLink(rename.Old);
        Tree_AddLink(rename.New);
    }

    private void Tree_UpdateFileLink(DataSourceFileLink fileLink) {
        if (!SearchAndFilterFile(fileLink)) {
            Tree_RemoveLink(fileLink);
            return;
        }

        var parentRow = FindParentRow(fileLink);
        if (parentRow?.Children is null) return;

        _filteredFileSystemChildrenCache.Remove(parentRow.Model.DataRelativePath.Path);

        UpdateRow(parentRow);
    }

    private void Tree_UpdateAll() {
        _filteredFileSystemChildrenCache.Clear();

        var currentlyExpandedRows = AssetTreeSource.Rows.OfType<IExpander>().Where(x => x.IsExpanded).Cast<IRow>().ToArray();

        var filteredRootItems = GetFilteredFileSystemChildren(_rootDirectory).ToArray();
        RootItems.LoadOptimized(filteredRootItems);

        foreach (var currentlyExpandedRow in currentlyExpandedRows) {
            var foundRow = AssetTreeSource.Rows.OfType<IRow>().FirstOrDefault(row => Equals(row.Model, currentlyExpandedRow.Model));
            if (foundRow is IExpander expander) {
                expander.IsExpanded = true;
            }
        }
    }

    private int CompareReferenceCount(IDataSourceLink? x, IDataSourceLink? y) {
        var checkNull = ObjectComparers.CheckNull(x, y);
        if (checkNull is not null) return checkNull.Value;

        var xAssetLink = AssetTypeService.GetAssetLink(x!.DataRelativePath);
        var yAssetLink = AssetTypeService.GetAssetLink(y!.DataRelativePath);
        checkNull = ObjectComparers.CheckNull(xAssetLink, yAssetLink);
        if (checkNull is not null) return checkNull.Value;

        var xRefCount = _referenceService.GetReferenceCount(xAssetLink!);
        var yRefCount = _referenceService.GetReferenceCount(yAssetLink!);

        return xRefCount.CompareTo(yRefCount);
    }
}
