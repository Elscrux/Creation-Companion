using Avalonia.Controls;
using CreationEditor.Avalonia.Views.Viewport;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using Serilog;
namespace CreationEditor.Avalonia.Services.Viewport.SkyRender;

public sealed class SkyRenderViewportFactory(
    ILogger logger,
    SkyRenderSceneController sceneController) : IViewportFactory {
    public bool IsMultiInstanceCapable => true;

    private readonly Signal<RxVoid> _viewportInitialized = new();
    public IObservable<RxVoid> ViewportInitialized => _viewportInitialized;

    public Task<Func<Control>> CreateViewport() {
        return Task.FromResult<Func<Control>>(() => {
            return new SkyRenderViewport(
                logger,
                sceneController,
                () => _viewportInitialized.OnNext(RxVoid.Default));
        });
    }
}
