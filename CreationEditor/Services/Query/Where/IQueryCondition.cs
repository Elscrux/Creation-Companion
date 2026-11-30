using CreationEditor.Core;
using CreationEditor.Services.Query.Select;
using DynamicData.Binding;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Services.Query.Where;

public sealed record QueryConditionMemento(
    object? CompareValue,
    QueryConditionMemento[] SubConditions,
    QueryFieldSelectorMemento FieldSelector,
    string SelectedFunctionOperator,
    bool IsOr,
    bool Negate);

public interface IQueryCondition : IReactiveObject, IMementoProvider<QueryConditionMemento>, IMementoReceiver<QueryConditionMemento> {
    IObservableCollection<IQueryCompareFunction> CompareFunctions { get; }
    IQueryCompareFunction? SelectedCompareFunction { get; }

    QueryConditionState ConditionState { get; set; }

    IQueryFieldSelector FieldSelector { get; }

    bool IsOr { get; set; }
    bool Negate { get; set; }

    IObservable<RxVoid> ConditionChanged { get; }
    IObservable<string> Summary { get; }

    bool Evaluate(object? obj);
}
