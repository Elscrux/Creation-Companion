using Autofac;
using CreationEditor.Avalonia.Models.Record.List.ExtraColumns;
using CreationEditor.Avalonia.Modules;
using CreationEditor.Avalonia.Services.Actions;
using CreationEditor.Avalonia.Services.Asset;
using CreationEditor.Avalonia.Services.Avalonia;
using CreationEditor.Avalonia.Services.Record.Browser;
using CreationEditor.Avalonia.Services.Record.Editor;
using CreationEditor.Avalonia.Services.Record.Provider;
using CreationEditor.Avalonia.ViewModels.Asset.Browser;
using CreationEditor.Avalonia.ViewModels.DataSource;
using CreationEditor.Avalonia.ViewModels.Mod;
using CreationEditor.Avalonia.ViewModels.Scripting;
using CreationEditor.Services.Archive;
using CreationEditor.Services.Asset;
using CreationEditor.Services.Mutagen.Mod;
using CreationEditor.Services.Mutagen.Record;
using CreationEditor.Services.Mutagen.Type;
using CreationEditor.Skyrim.Avalonia.Models.Record.List.ExtraColumns;
using CreationEditor.Skyrim.Avalonia.Resources.Constants;
using CreationEditor.Skyrim.Avalonia.Services.Asset;
using CreationEditor.Skyrim.Avalonia.Services.Avalonia;
using CreationEditor.Skyrim.Avalonia.Services.Map;
using CreationEditor.Skyrim.Avalonia.Services.Record.Actions;
using CreationEditor.Skyrim.Avalonia.Services.Record.Browser;
using CreationEditor.Skyrim.Avalonia.Services.Record.Editor;
using CreationEditor.Skyrim.Avalonia.Services.Record.List;
using CreationEditor.Skyrim.Avalonia.Services.Viewport;
using CreationEditor.Skyrim.Avalonia.Services.Viewport.SkyRender;
using CreationEditor.Skyrim.Avalonia.ViewModels.Asset.Browser;
using CreationEditor.Skyrim.Avalonia.ViewModels.DataSource;
using CreationEditor.Skyrim.Avalonia.ViewModels.Record.Browser;
using CreationEditor.Skyrim.Avalonia.ViewModels.Record.Editor.MajorRecord.Faction;
using CreationEditor.Skyrim.Avalonia.ViewModels.Record.List;
using CreationEditor.Skyrim.Avalonia.ViewModels.Record.Provider;
using CreationEditor.Skyrim.Avalonia.Views.Record.Editor.MajorRecord.Book.Preview;
using CreationEditor.Skyrim.Services.Asset;
using CreationEditor.Skyrim.Services.Mod;
using CreationEditor.Skyrim.Services.Record;
using CreationEditor.Skyrim.Services.Types;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Strings;
namespace CreationEditor.Skyrim.Avalonia.Modules;

public sealed class SkyrimModule : GameSpecificModule<ISkyrimMod, ISkyrimModGetter> {
    protected override GameRelease GameRelease => GameRelease.SkyrimSE;

    protected override IReg<IMutagenCommonAspectsProvider> MutagenCommonTypeProvider => Register<SkyrimCommonAspectsProvider>();
    protected override IReg<IModInfoProvider<ISkyrimModGetter>> ModInfoProvider => Register<SkyrimModInfoProvider>();
    protected override IReg<IRecordBrowserGroupProvider> RecordBrowserGroupProvider => Register<SkyrimRecordBrowserGroupProvider>();
    protected override IReg<IRecordProviderFactory> RecordProviderFactory => Register<SkyrimRecordProviderFactory>();
    protected override IReg<IRecordEditorFactory> RecordEditorFactory => Register<SkyrimRecordEditorFactory>();
    protected override IReg<IModGetterVM> ModGetterVM => Register<SkyrimModGetterVM>();

    protected override IReg<ICellBrowserFactory> CellBrowserFactory => Register<SkyrimCellBrowserFactory>();
    protected override IReg<IApplicationIconProvider> ApplicationIconProvider => Register<SkyrimApplicationIconProvider>();
    protected override IReg<IAssetContextActionsProvider> AssetContextActionsProvider => Register<SkyrimAssetContextActionsProvider>();

    protected override IReg<IArchiveService> ArchiveService => Register<ArchiveService>();
    protected override IReg<IAssetBrowserVM> AssetBrowserVM => Register<AssetBrowserVM>();
    protected override IReg<IDataSourceSelectionVM> DataSourceSelectionVM => Register<DataSourceSelectionVM>();
    protected override IReg<IAssetTypeProvider> AssetTypeProvider => Register<SkyrimAssetTypeProvider>();
    protected override IReg<IAssetIconService> AssetIconService => Register<SkyrimAssetIconService>();

    protected override IReg<IScriptVM> ScriptVM => Register<PapyrusScriptVM>();

    protected override void Load(ContainerBuilder builder) {
        base.Load(builder);

        // Strings
        builder.RegisterInstance(EnumConstants.Languages.ToArray())
            .As<IEnumerable<Language>>()
            .SingleInstance();

        // Controller
        builder.RegisterType<ConditionCopyPasteController>()
            .As<IConditionCopyPasteController>()
            .SingleInstance();

        // Provider
        builder.RegisterType<CellActionsProvider>()
            .AsSelf();
        builder.RegisterType<InteriorCellsProvider>()
            .AsSelf();
        builder.RegisterType<ExteriorCellsProvider>()
            .AsSelf();
        builder.RegisterType<PlacedProvider>()
            .AsSelf();
        builder.RegisterType<FactionEditorActionsProvider>()
            .As<IRecordEditorActionsProvider>()
            .SingleInstance();

        // Service
        builder.RegisterType<SkyRenderRuntimeService>()
            .As<IViewportRuntimeService>();

        builder.RegisterType<RegionMapCreator>()
            .AsSelf();

        builder.RegisterType<LightRecordRemappingPreprocessor>()
            .As<IRecordRemappingPreprocessor>()
            .SingleInstance();

        // View Model
        builder.RegisterType<InteriorCellsVM>()
            .AsSelf();
        builder.RegisterType<ExteriorCellsVM>()
            .AsSelf();
        builder.RegisterType<PlacedListVM>()
            .AsSelf();
        builder.RegisterType<CellBrowserVM>()
            .As<ICellBrowserVM>();

        builder.RegisterAssemblyTypes(typeof(FactionEditorVM).Assembly)
            .Where(x => x.Name.Contains("EditorVM"))
            .AsImplementedInterfaces();

        // Extra Columns
        builder.RegisterAssemblyTypes(typeof(ModeledExtraColumns).Assembly)
            .AssignableTo<IUntypedExtraColumns>()
            .AsImplementedInterfaces();

        // Converter
        builder.RegisterType<HtmlConverter>()
            .AsSelf();
    }
}
