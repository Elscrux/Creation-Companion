using Avalonia.Controls;
using CreationEditor.Avalonia.Views.Viewport;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
namespace CreationEditor.Avalonia.Services.Viewport.SkyRender;

public sealed class SkyRenderViewportFactory : IViewportFactory {
    public bool IsMultiInstanceCapable => false;
    public IObservable<RxVoid> ViewportInitialized => Signal.Never<RxVoid>();

    public Task<Func<Control>> CreateViewport() {
        return Task.FromResult<Func<Control>>(() => {
            return new SkyRenderViewport();
        });
    }
}
