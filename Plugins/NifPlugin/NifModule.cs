using Autofac;
using CreationEditor.Services.Plugin;
using NifPlugin.Services;
using NifPlugin.ViewModels;
namespace NifPlugin;

public class NifModule : ExtensionModule {
    protected override void Load(ContainerBuilder builder) {
        base.Load(builder);

        builder.RegisterType<NifPlugin>();
        builder.RegisterType<NifVM>();

        builder.RegisterType<NifEditVertexColorService>();
        builder.RegisterType<NifEditCollisionService>();
        builder.RegisterType<NifBatchService>();

        builder.RegisterType<NifVMFactory>()
            .SingleInstance();
    }
}
