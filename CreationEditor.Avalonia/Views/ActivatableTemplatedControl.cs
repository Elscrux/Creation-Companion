using Avalonia.Controls.Primitives;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
namespace CreationEditor.Avalonia.Views;

public class ActivatableTemplatedControl : TemplatedControl, IActivatableView, IDisposable {
    protected readonly MultipleDisposable ActivatedDisposable = new();
    protected readonly MultipleDisposable TemplateDisposable = new();
    private readonly IDisposable _activationDisposable;

    protected ActivatableTemplatedControl() {
        _activationDisposable = this.WhenActivated(disposables => {
            new ActionDisposable(() => ActivatedDisposable.Clear())
                .DisposeWith(disposables);

            WhenActivated();
        });
    }

    protected virtual void WhenActivated() {}

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e) {
        base.OnApplyTemplate(e);
        TemplateDisposable.Clear();
    }

    public void Dispose() {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing) {
        if (!disposing) return;

        ActivatedDisposable.Dispose();
        TemplateDisposable.Dispose();
        _activationDisposable.Dispose();
    }
}
