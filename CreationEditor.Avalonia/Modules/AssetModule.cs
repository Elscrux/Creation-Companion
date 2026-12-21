using Autofac;
using CreationEditor.Avalonia.Services.Asset;
using CreationEditor.Avalonia.ViewModels.Asset.Picker;
using CreationEditor.Services.Asset;
namespace CreationEditor.Avalonia.Modules;

public sealed class AssetModule : Module {
    protected override void Load(ContainerBuilder builder) {
        builder.RegisterType<AssetTypeService>()
            .As<IAssetTypeService>();

        builder.RegisterType<ImageLoader>()
            .As<IImageLoader>();

        builder.RegisterType<AssetController>()
            .As<IAssetController>()
            .SingleInstance();

        builder.RegisterType<AssetTreeBuilder>()
            .As<IAssetTreeBuilder>()
            .SingleInstance();

        builder.RegisterType<AssetLinkPickerVM>()
            .AsSelf()
            .InstancePerDependency();

        builder.RegisterType<NifModificationService>()
            .As<IModelModificationService>();

        builder.RegisterType<NifService>()
            .As<IModelService>();
    }
}
