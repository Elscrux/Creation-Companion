using FluentAvalonia.UI.Windowing;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
namespace CreationEditor.Avalonia.Views;

public class ActivatableAppWindow : FAAppWindow, IActivatableView, IDisposable {
    protected readonly MultipleDisposable ActivatedDisposable = new();
    private readonly IDisposable _activationDisposable;

    protected ActivatableAppWindow() {
        _activationDisposable = this.WhenActivated(disposables => {
            new ActionDisposable(() => ActivatedDisposable.Clear())
                .DisposeWith(disposables);

            WhenActivated();
        });
    }

    protected virtual void WhenActivated() {}

    public void Dispose() {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing) {
        if (!disposing) return;

        ActivatedDisposable.Dispose();
        _activationDisposable.Dispose();
    }
}
