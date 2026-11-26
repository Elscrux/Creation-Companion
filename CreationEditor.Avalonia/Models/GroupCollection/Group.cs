using ReactiveUI;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.Models.GroupCollection;

public sealed partial class Group<T> : ReactiveObject, IDisposable {
    private readonly MultipleDisposable _disposables = new();

    public Func<T, object?> Selector { get; }
    [Reactive] public partial bool IsGrouped { get; set; }

    public Group(Func<T, object?> selector, bool isGrouped) {
        Selector = selector;
        IsGrouped = isGrouped;
    }

    public MultipleDisposable Disposables => _disposables;
    public void Dispose() => _disposables.Dispose();
    public void Add(IDisposable disposable) => _disposables.Add(disposable);
}
