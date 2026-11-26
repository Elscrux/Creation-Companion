using ReactiveUI.Primitives.Disposables;
namespace CreationEditor;

public interface IMultipleDisposables : IDisposable {
    MultipleDisposable Disposables { get; }
}
