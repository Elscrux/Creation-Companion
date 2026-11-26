using Avalonia.Media;
using CreationEditor.Avalonia.Services.Avalonia;
using FluentAvalonia.UI.Windowing;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.Views.Startup;

[IReactiveObject]
public sealed partial class StartupSplashScreen : IFAApplicationSplashScreen {
    public string AppName => "Creation Companion";
    [Reactive] public partial IImage AppIcon { get; set; }
    public object SplashScreenContent { get; }
    public int MinimumShowTime => 0;

    public StartupSplashScreen(IApplicationIconProvider applicationIconProvider) {
        AppIcon = applicationIconProvider.SpinningIcon;
        SplashScreenContent = new SplashScreen(this);
    }

    public Task RunTasks(CancellationToken cancellationToken) => Task.CompletedTask;
}
