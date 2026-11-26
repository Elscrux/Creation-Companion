using System.Text;
using CreationEditor.Services.Query.Select;
using DynamicData.Binding;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Extensions;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Services.Query.Where;

[IReactiveObject]
public sealed partial class QueryCondition : IQueryCondition, IDisposable {
    private readonly IQueryConditionFactory _queryConditionFactory;
    private readonly MultipleDisposable _disposables = new();

    [Reactive] public partial QueryConditionState ConditionState { get; set; }
    public IQueryFieldSelector FieldSelector { get; }

    public IObservableCollection<IQueryCompareFunction> CompareFunctions { get; } = new ObservableCollectionExtended<IQueryCompareFunction>();
    [Reactive] public partial IQueryCompareFunction? SelectedCompareFunction { get; set; }

    public IObservableCollection<IQueryCondition> SubConditions => ConditionState.SubConditions;
    public object? CompareValue {
        get => ConditionState.CompareValue;
        set => ConditionState.CompareValue = value;
    }

    [Reactive] public partial bool IsOr { get; set; }
    [Reactive] public partial bool Negate { get; set; }

    public IObservable<RxVoid> ConditionChanged { get; }
    public IObservable<string> Summary { get; }

    public QueryCondition(
        IQueryConditionFactory queryConditionFactory,
        IQueryCompareFunctionFactory queryCompareFunctionFactory,
        Type? recordType = null) {
        _queryConditionFactory = queryConditionFactory;
        FieldSelector = new ReflectionQueryFieldSelector { RecordType = recordType };
        ConditionState = new QueryConditionState(SelectedCompareFunction, FieldSelector.SelectedField?.Type, _queryConditionFactory);

        var conditionStateChanges = this.WhenAnyValue(x => x.ConditionState);

        var subConditionsChanged = conditionStateChanges
            .Select(s => s.SubConditions.SelectWhenCollectionChanges(() => s.SubConditions
                .Select(x => x.ConditionChanged)
                .Merge()))
            .SwitchTo();

        var functionChanged = this.WhenAnyValue(x => x.SelectedCompareFunction);

        var conditionChanged = this.WhenAnyValue(x => x.ConditionState.CompareValue)
            .Void()
            .Merge(functionChanged.Void())
            .Merge(subConditionsChanged);

        ConditionChanged = this.WhenAnyValue(
                x => x.SelectedCompareFunction,
                x => x.Negate,
                x => x.IsOr,
                x => x.FieldSelector.SelectedField)
            .Void()
            .Merge(conditionChanged);

        this.WhenAnyValue(x => x.FieldSelector.SelectedField)
            .WhereNotNull()
            .SubscribePrimitives(field => {
                if (recordType == field.Type) return;

                CompareFunctions.LoadOptimized(queryCompareFunctionFactory.Get(field.Type));
                SelectedCompareFunction = CompareFunctions.FirstOrDefault();
                ConditionState = new QueryConditionState(SelectedCompareFunction, field.Type, _queryConditionFactory);
            })
            .DisposeWith(_disposables);

        functionChanged
            .Pairwise()
            .SubscribePrimitives(function => {
                if (FieldSelector.SelectedField is null) return;

                // Don't update if the fields are the same
                if (function.Previous is not null && function.Current is not null) {
                    var old = function.Previous.GetField(FieldSelector.SelectedField.Type);
                    var updated = function.Current.GetField(FieldSelector.SelectedField.Type);
                    if (Equals(old, updated)) return;
                }

                ConditionState = new QueryConditionState(function.Current, FieldSelector.SelectedField?.Type, _queryConditionFactory);
            })
            .DisposeWith(_disposables);

        Summary = this.WhenAnyValue(
                x => x.FieldSelector.SelectedField,
                x => x.Negate,
                x => x.IsOr,
                x => x.SelectedCompareFunction,
                x => x.ConditionState.CompareValue,
                (field, negate, or, function, compareValue) => (Field: field, Negate: negate, Or: or, Function: function, CompareValue: compareValue))
            .CombineLatest(conditionStateChanges
                    .Select(s => s.SubConditions.SelectWhenCollectionChanges(() => s.Summary.Select(x => (Summaries: x, State: s))))
                    .SwitchTo(),
                (condition, x) => (Condition: condition, x.Summaries, x.State))
            .Select(CreateSummary);
    }

    private static string CreateSummary(
        ((IQueryField? Field, bool Negate, bool Or, IQueryCompareFunction? Function, object? CompareValue) Condition, IList<string> Summaries,
            QueryConditionState State) x) {
        var stringBuilder = new StringBuilder();
        stringBuilder.Append(x.Condition.Field?.Name);
        if (x.Condition.Negate) {
            stringBuilder.Append(" Not");
        }

        if (x.Condition.Function is not null) {
            var conditionCompareValue = x.Summaries.Count > 0
                ? $"({x.State.GetFullSummary(x.Summaries)})"
                : x.Condition.CompareValue;

            stringBuilder.Append($" {x.Condition.Function.Operator} {conditionCompareValue}");
        }

        return stringBuilder.ToString();
    }

    public bool Evaluate(object? obj) {
        if (SelectedCompareFunction is null
         || FieldSelector.SelectedField is null) {
            return false;
        }

        var fieldValue = FieldSelector.SelectedField.GetValue(obj);
        if (fieldValue is null) return false;

        return SelectedCompareFunction.Evaluate(ConditionState, fieldValue);
    }

    public QueryConditionMemento CreateMemento() {
        return new QueryConditionMemento(
            CompareValue,
            SubConditions.Select(c => c.CreateMemento()).ToArray(),
            FieldSelector.CreateMemento(),
            SelectedCompareFunction?.Operator ?? string.Empty,
            IsOr,
            Negate);
    }

    public void RestoreMemento(QueryConditionMemento memento) {
        // Field
        FieldSelector.RestoreMemento(memento.FieldSelector);
        SelectedCompareFunction = CompareFunctions.FirstOrDefault(x => x.Operator == memento.SelectedFunctionOperator)
         ?? CompareFunctions.FirstOrDefault();

        // Function and Compare Value
        ConditionState = new QueryConditionState(SelectedCompareFunction, FieldSelector.SelectedField?.Type);
        CompareValue = memento.CompareValue;
        SubConditions.AddRange(memento.SubConditions.Select(x => {
            var queryCondition = _queryConditionFactory.Create();
            queryCondition.RestoreMemento(x);
            return queryCondition;
        }));

        // Flags
        IsOr = memento.IsOr;
        Negate = memento.Negate;
    }

    public void Dispose() => _disposables.Dispose();
    public void Add(IDisposable disposable) => _disposables.Add(disposable);
}
