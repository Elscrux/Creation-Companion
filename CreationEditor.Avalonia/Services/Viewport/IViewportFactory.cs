using Avalonia.Controls;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.Services.Viewport;

public interface IViewportFactory {
    /// <summary>
    /// This viewport factory is capable of creating multiple instances of the same viewport
    /// </summary>
    bool IsMultiInstanceCapable { get; }

    /// <summary>
    /// Create a viewport
    /// </summary>
    /// <returns>Created viewport</returns>
    Task<Func<Control>> CreateViewport();

    /// <summary>
    /// Emits an event when a viewport is fully initialized
    /// </summary>
    IObservable<RxVoid> ViewportInitialized { get; }
}
