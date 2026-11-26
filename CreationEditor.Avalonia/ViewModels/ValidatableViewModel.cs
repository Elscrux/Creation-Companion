using System.Collections;
using System.Runtime.CompilerServices;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Validation.Helpers;
namespace CreationEditor.Avalonia.ViewModels;

// Adapted from Noggog.WPF
public abstract class ValidatableViewModel : ReactiveValidationObject, IActivatableViewModel, IMultipleDisposables {
    protected readonly MultipleDisposable ActivatedDisposable = new();
    public MultipleDisposable Disposables => _multipleDisposable.Value;
    private readonly Lazy<MultipleDisposable> _multipleDisposable = new();
    public ViewModelActivator Activator { get; } = new();

    protected ValidatableViewModel() {
        this.WhenActivated(disposable => {
            new ActionDisposable(() => ActivatedDisposable.Clear())
                .DisposeWith(disposable);

            WhenActivated();
        });
    }

    protected virtual void WhenActivated() {}

    protected void RaiseAndSetIfChanged<T>(ref T item, T newItem, [CallerMemberName] string? propertyName = null) {
        if (EqualityComparer<T>.Default.Equals(item, newItem)) return;

        item = newItem;
        this.RaisePropertyChanged(propertyName);
    }

    protected void RaiseAndSetIfChanged<T>(
        ref T item,
        T newItem,
        ref bool hasBeenSet,
        bool newHasBeenSet,
        string name,
        string hasBeenSetName) {
        if (!newHasBeenSet) {
            RaiseAndSetIfChanged(ref hasBeenSet, newHasBeenSet, hasBeenSetName);
        }
        RaiseAndSetIfChanged(ref item, newItem, name);
        if (!newHasBeenSet) return;

        RaiseAndSetIfChanged(ref hasBeenSet, newHasBeenSet, hasBeenSetName);
    }

    protected void RaiseAndSetIfChanged<T>(
        ref T item,
        T newItem,
        BitArray hasBeenSet,
        bool newHasBeenSet,
        int index,
        string name,
        string hasBeenSetName) {
        var hasBeen = hasBeenSet[index];
        var flag = EqualityComparer<T>.Default.Equals(item, newItem);
        if (hasBeen != newHasBeenSet) {
            hasBeenSet[index] = newHasBeenSet;
        }
        if (!flag) {
            item = newItem;
            this.RaisePropertyChanged(name);
        }
        if (hasBeen == newHasBeenSet) return;

        this.RaisePropertyChanged(hasBeenSetName);
    }

    protected void RaiseAndSetIfChanged(
        BitArray hasBeenSet,
        bool newHasBeenSet,
        int index,
        string name) {
        if (hasBeenSet[index] == newHasBeenSet) return;

        hasBeenSet[index] = newHasBeenSet;
        this.RaisePropertyChanged(name);
    }

    public override string ToString() => GetType().Name;

    public void Dispose() {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing) {
        if (!disposing) return;

        ActivatedDisposable.Dispose();
        if (_multipleDisposable.IsValueCreated) {
            _multipleDisposable.Value.Dispose();
        }
    }

    public void Add(IDisposable disposable) => _multipleDisposable.Value.Add(disposable);
}
