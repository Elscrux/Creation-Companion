using System.IO.Abstractions;
using Autofac;
using CreationEditor.Avalonia.Models.Record.List.ExtraColumns;
using CreationEditor.Avalonia.Services.Actions;
using CreationEditor.Avalonia.Services.Asset;
using CreationEditor.Avalonia.Services.Avalonia;
using CreationEditor.Avalonia.Services.Avalonia.Font;
using CreationEditor.Avalonia.Services.Busy;
using CreationEditor.Avalonia.Services.Exceptions;
using CreationEditor.Avalonia.Services.HotKey;
using CreationEditor.Avalonia.Services.Record.List;
using CreationEditor.Avalonia.Services.Record.List.ExtraColumns;
using CreationEditor.Avalonia.Services.Record.Prefix;
using CreationEditor.Avalonia.Services.Record.Provider;
using CreationEditor.Avalonia.Services.Strings;
using CreationEditor.Avalonia.Services.Viewport;
using CreationEditor.Avalonia.Services.Viewport.SkyRender;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Avalonia.ViewModels.Analyzer;
using CreationEditor.Avalonia.ViewModels.Asset.Picker.File;
using CreationEditor.Avalonia.ViewModels.DataSource;
using CreationEditor.Avalonia.ViewModels.Mod;
using CreationEditor.Avalonia.ViewModels.Record.Browser;
using CreationEditor.Avalonia.ViewModels.Record.List;
using CreationEditor.Avalonia.ViewModels.Record.Prefix;
using CreationEditor.Avalonia.ViewModels.Reference;
using CreationEditor.Avalonia.Views.Startup;
using CreationEditor.Services.Asset;
using CreationEditor.Services.Cache;
using CreationEditor.Services.DataSource;
using CreationEditor.Services.Environment;
using CreationEditor.Services.Filter;
using CreationEditor.Services.Lifecycle;
using CreationEditor.Services.Mutagen.Font;
using CreationEditor.Services.Mutagen.Mod;
using CreationEditor.Services.Mutagen.Mod.Save;
using CreationEditor.Services.Mutagen.Type;
using CreationEditor.Services.Opal;
using CreationEditor.Services.Plugin;
using CreationEditor.Services.Serialization.Json;
using CreationEditor.Services.Settings;
using CreationEditor.Services.State;
using CreationEditor.Services.UserInput;
using FluentAvalonia.UI.Windowing;
using ktsu.CredentialCache;
using ktsu.CredentialCache.Storage;
using Mutagen.Bethesda.Fonts;
using Mutagen.Bethesda.Fonts.DI;
using Mutagen.Bethesda.Plugins;
namespace CreationEditor.Avalonia.Modules;

public sealed class MainModule : Module {
    protected override void Load(ContainerBuilder builder) {
        // General
        builder.RegisterType<LifecycleStartup>()
            .As<ILifecycleStartup>();

        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        builder.RegisterAssemblyTypes(assemblies)
            .AssignableTo<ILifecycleTask>()
            .As<ILifecycleTask>();

        builder.Register<Func<Type, object?>>(x => {
            var c = x.Resolve<IComponentContext>();
            return c.ResolveOptional;
        });

        builder.RegisterAssemblyTypes(assemblies)
            .AssignableTo<ISettingNode>()
            .As<ISettingNode>();

        builder.RegisterAssemblyTypes(assemblies)
            .AssignableTo<ISetting>()
            .As<ISetting>();

        builder.RegisterInstance(new FileSystem())
            .As<IFileSystem>()
            .SingleInstance();

        builder.RegisterType<WildcardSearchFilter>()
            .As<ISearchFilter>()
            .SingleInstance();

        builder.RegisterType<RecordBrowserSettings>()
            .As<IRecordBrowserSettings>();

        builder.RegisterType<TextureInfoService>()
            .As<ITextureInfoService>()
            .SingleInstance();

        builder.RegisterType<GetFontConfigListing>()
            .As<IGetFontConfigListing>();

        builder.RegisterType<GetFontConfig>()
            .As<IGetFontConfig>();

        builder.RegisterType<FontProvider>()
            .As<IFontProvider>();

        builder.RegisterType<StartupSplashScreen>()
            .As<IFAApplicationSplashScreen>();

        // Credential cache backed by the OS keyring, used to store the API keys
        builder.Register(_ => new CredentialCache(CredentialStoreFactory.CreateDefault("CreationCompanion")))
            .SingleInstance();

        // Services
        builder.RegisterType<StringLanguageProvider>()
            .As<IStringLanguageProvider>()
            .SingleInstance();

        builder.RegisterType<AvaloniaUserInputService>()
            .As<IUserInputService>()
            .SingleInstance();

        builder.RegisterType<LoadOrderSorter>()
            .As<ILoadOrderSorter>()
            .SingleInstance();

        builder.RegisterType<DataSourceService>()
            .As<IDataSourceService>()
            .SingleInstance();

        builder.RegisterType<SharedDataSourceWatcherProvider>()
            .As<IDataSourceWatcherProvider>()
            .SingleInstance();

        builder.RegisterType<OplFileReader>()
            .As<IOplFileReader>()
            .SingleInstance();

        builder.RegisterType<FileSystemDataSourceWatcher>()
            .As<IDataSourceWatcher>();

        builder.RegisterType<BusyService>()
            .As<IBusyService>()
            .SingleInstance();

        builder.RegisterType<ModService>()
            .As<IModService>()
            .SingleInstance();

        builder.RegisterType<ModSaveService>()
            .As<IModSaveService>()
            .SingleInstance();

        builder.RegisterDecorator<AutoSaveService, IModSaveService>();
        builder.RegisterType<AutoSaveService>()
            .As<IAutoSaveService>();

        builder.RegisterType<HotkeyService>()
            .As<IHotkeyService>()
            .SingleInstance();

        // Provider
        builder.RegisterType<PluginsFolderAssemblyProvider>()
            .As<IPluginAssemblyProvider>()
            .SingleInstance();

        builder.RegisterType<JsonSerializerSettingsProvider>()
            .As<IJsonSerializerSettingsProvider>();

        builder.RegisterType<MutagenTypeProvider>()
            .As<IMutagenTypeProvider>()
            .SingleInstance();

        builder.RegisterType<ModSaveLocationProvider>()
            .As<IModSaveLocationProvider>()
            .SingleInstance();

        builder.RegisterType<IgnoredDirectoriesProvider>()
            .As<IIgnoredDirectoriesProvider>()
            .SingleInstance();

        builder.RegisterType<CacheLocationProvider>()
            .As<ICacheLocationProvider>();

        builder.RegisterGeneric(typeof(JsonStateRepository<,,>))
            .As(typeof(IStateRepository<,,>))
            .SingleInstance();

        builder.RegisterGeneric(typeof(CachedStateRepository<,,>))
            .As(typeof(ICachedStateRepository<,,>))
            .SingleInstance();

        builder.RegisterGeneric(typeof(StateRepositoryFactory<,,>))
            .As(typeof(IStateRepositoryFactory<,,>))
            .SingleInstance();

        builder.RegisterType<StringStateIdentifier>()
            .As<IStateIdentifier<string>>();

        builder.RegisterType<GuidStateIdentifier>()
            .As<IStateIdentifier<Guid>>();

        builder.RegisterType<NamedGuidStateIdentifier>()
            .As<IStateIdentifier<NamedGuid>>();

        builder.RegisterType<FormLinkStateIdentifier>()
            .As<IStateIdentifier<IFormLinkGetter>>();

        builder.RegisterType<ModScopeProviderVM>()
            .AsSelf()
            .As<IModScopeProvider>()
            .As<IModScopeProviderVM>();

        builder.RegisterType<MenuItemProvider>()
            .As<IMenuItemProvider>()
            .SingleInstance();

        builder.RegisterAssemblyTypes(typeof(IUntypedExtraColumns).Assembly)
            .AssignableTo<IUntypedExtraColumns>()
            .AsImplementedInterfaces();

        builder.RegisterType<ExtraColumnProvider>()
            .As<IExtraColumnProvider>()
            .SingleInstance();

        builder.RegisterType<GameFontLoader>()
            .As<IGameFontLoader>()
            .SingleInstance();

        builder.RegisterType<RecordPrefixService>()
            .As<IRecordPrefixService>()
            .As<ILifecycleTask>()
            .SingleInstance();

        builder.RegisterType<GenericContextActionsProvider>()
            .As<IGenericContextActionsProvider>()
            .SingleInstance();

        builder.RegisterType<TaskDialogProvider>()
            .As<ITaskDialogProvider>()
            .SingleInstance();

        builder.RegisterType<MainWindowProvider>()
            .As<IMainWindowProvider>()
            .SingleInstance();

        builder.RegisterType<FilePickerService>()
            .As<IFilePickerService>();

        builder.RegisterType<FolderPickerService>()
            .As<IFolderPickerService>();

        builder.RegisterType<UiCrashHandler>()
            .SingleInstance();

        // Factory
        builder.RegisterType<SkyRenderSceneController>()
            .AsSelf()
            .SingleInstance();

        builder.RegisterType<SkyRenderViewportFactory>()
            .As<IViewportFactory>()
            .SingleInstance();

        builder.RegisterType<ReferenceBrowserVMFactory>()
            .As<IReferenceBrowserVMFactory>()
            .SingleInstance();

        builder.RegisterType<FontProviderFactory>()
            .AsSelf();

        builder.RegisterType<CachedFontProviderFactory>()
            .As<IFontProviderFactory>()
            .SingleInstance();

        // Pipeline
        builder.RegisterType<SavePipeline>()
            .As<ISavePipeline>()
            .SingleInstance();

        // Builder
        builder.RegisterType<ExtraColumnsBuilder>()
            .As<IExtraColumnsBuilder>();

        builder.RegisterType<RecordListVMBuilder>()
            .As<IRecordListVMBuilder>();

        // View Model
        builder.RegisterType<MainVM>()
            .SingleInstance();

        builder.RegisterType<ModSelectionVM>()
            .AsSelf();

        builder.RegisterType<RecordBrowserVM>()
            .As<IRecordBrowserVM>();

        builder.RegisterType<RecordListVM>()
            .As<IRecordListVM>();

        builder.RegisterType<ReferenceBrowserVM>()
            .AsSelf();

        builder.RegisterType<ReferenceRemapperVM>()
            .AsSelf();

        builder.RegisterType<RecordReferenceVM>()
            .AsSelf();

        builder.RegisterType<RecordPrefixVM>()
            .AsSelf();

        builder.RegisterType<AssetReferenceVM>()
            .AsSelf();

        builder.RegisterType<MultiFilePickerVM>()
            .AsSelf();

        builder.RegisterType<SingleDataSourcePickerVM>()
            .AsSelf();

        builder.RegisterType<SingleModPickerVM>()
            .AsSelf();

        builder.RegisterType<MultiModPickerVM>()
            .AsSelf();

        builder.RegisterType<ModCreationVM>()
            .AsSelf();

        builder.RegisterType<AnalyzerResultVM>()
            .AsSelf();
    }
}
