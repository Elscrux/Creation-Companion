using Autofac;
using CreationEditor.Avalonia.Services.Analyzer;
using CreationEditor.Avalonia.ViewModels.Record.Editor;
using CreationEditor.Services.Analyzer;
namespace CreationEditor.Avalonia.Modules;

public sealed class AnalyzerModule : Module {
    protected override void Load(ContainerBuilder builder) {
        builder.RegisterType<RecordAnalyzerRunner>()
            .As<IRecordAnalyzerRunner>()
            .SingleInstance();

        builder.RegisterType<AnalyzerResultInfoFactory>()
            .As<IAnalyzerResultInfoFactory>()
            .SingleInstance();

        builder.RegisterType<FormattedTopicFormatter>()
            .As<IFormattedTopicFormatter>()
            .SingleInstance();

        builder.RegisterType<RecordAnalyzerPanelVM>()
            .AsSelf();
    }
}
