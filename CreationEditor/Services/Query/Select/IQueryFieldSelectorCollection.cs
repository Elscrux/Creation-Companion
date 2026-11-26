using CreationEditor.Core;
using DynamicData.Binding;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Services.Query.Select;

public sealed record QueryFieldSelectorCollectionMemento(IReadOnlyList<QueryFieldSelectorMemento> Selectors);

public interface IQueryFieldSelectorCollection : IReactiveObject,
    IMementoProvider<QueryFieldSelectorCollectionMemento>,
    IMementoReceiver<QueryFieldSelectorCollectionMemento> {
    IObservableCollection<IQueryFieldSelector> Selectors { get; }
    IObservable<RxVoid> SelectionChanged { get; }

    ReactiveCommand<RxVoid, RxVoid> AddNextSelectorCommand { get; }

    void SetRootType(Type type);

    object? GetValue(object? obj);
    string GetFieldName();
}
