using System.Runtime.CompilerServices;
using Avalonia.Headless.XUnit;
using ReactiveUI;
using ReactiveUI.Avalonia;
using ReactiveUI.Builder;
using ReactiveUI.Primitives.Concurrency;
using Splat;
[assembly: AvaloniaTestFramework]
namespace CreationEditor.Skyrim.Avalonia.Tests;

internal static class Initializer {
    [ModuleInitializer]
    public static void Initialize() {
        RxAppBuilder.CreateReactiveUIBuilder()
            .WithPlatformServices()
            .WithCoreServices()
            .BuildApp();

        // Tests run synchronously: bind the main thread scheduler to an immediate sequencer so
        // ObserveOnGui delivers inline instead of deferring to a dispatcher that headless tests don't pump
        RxSchedulers.MainThreadScheduler = Sequencer.Immediate;

        // Register the Avalonia activation for view fetcher, normally registered by ReactiveUI.Avalonia
        Locator.CurrentMutable.Register(() => new AvaloniaActivationForViewFetcher(), typeof(IActivationForViewFetcher));
    }
}
