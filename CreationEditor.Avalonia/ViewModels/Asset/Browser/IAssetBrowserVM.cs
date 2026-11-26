using Avalonia.Controls;
using CreationEditor.Avalonia.Services.Actions;
using CreationEditor.Avalonia.Services.Asset;
using CreationEditor.Avalonia.ViewModels.DataSource;
using CreationEditor.Services.Asset;
using CreationEditor.Services.DataSource;
using Mutagen.Bethesda.Assets;
using Mutagen.Bethesda.Plugins.Assets;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.ViewModels.Asset.Browser;

public enum TextureFormatFilter {
    All,
    BC1_UNORM,
    BC2_UNORM,
    BC3_UNORM,
    BC4_UNORM,
    BC5_UNORM,
    BC7_UNORM,
    Other,
}

public interface IAssetBrowserVM : IReactiveObject {
    string SearchText { get; set; }
    bool ShowEmptyDirectories { get; set; }
    bool ShowIgnoredDirectories { get; set; }
    bool ShowReferencedFiles { get; set; }
    bool ShowOrphanedFiles { get; set; }
    bool ShowOtherFiles { get; set; }
    bool ShowOnlyMissingLinks { get; set; }
    bool ShowTextures { get; set; }
    TextureFormatFilter TextureFormatFilter { get; set; }
    double TextureMinWidth { get; set; }
    double TextureMaxWidth { get; set; }
    double TextureMinHeight { get; set; }
    double TextureMaxHeight { get; set; }
    bool HasTextureFilters { get; set; }
    bool IsBusyFilteringTextures { get; set; }
    bool ShowModels { get; set; }
    bool ShowScriptSources { get; set; }
    bool ShowScripts { get; set; }
    bool ShowSounds { get; set; }
    bool ShowMusic { get; set; }
    bool ShowBehaviors { get; set; }
    bool ShowBodyTextures { get; set; }
    bool ShowDeformedModels { get; set; }
    bool ShowInterfaces { get; set; }
    bool ShowSeq { get; set; }
    bool ShowTranslations { get; set; }

    ReactiveCommand<RxVoid, RxVoid> ClearTextureFiltersCommand { get; }
    ReactiveCommand<RxVoid, RxVoid> UndoCommand { get; }
    ReactiveCommand<RxVoid, RxVoid> RedoCommand { get; }

    ReactiveCommand<DataRelativePath, RxVoid> MoveToPathCommand { get; }

    bool IsBusyLoadingAssets { get; set; }
    bool IsBusyLoadingReferences { get; set; }

    HierarchicalTreeDataGridSource<IDataSourceLink> AssetTreeSource { get; }

    SingleDataSourcePickerVM DataSourcePickerVM { get; }
    IAssetContextActionsProvider AssetContextActionsProvider { get; }
    IGenericContextActionsProvider GenericContextActionsProvider { get; }
    IAssetTypeService AssetTypeService { get; }
    IAssetIconService AssetIconService { get; }

    IAssetLinkGetter? GetAssetLink(IDataSourceLink fileLink);
    Task Drop(DataSourceDirectoryLink dstDirectory, IEnumerable<IDataSourceLink> draggedLinks);
    IEnumerable<Control> GetContextMenuItems(IEnumerable<IDataSourceLink> assets);
}
