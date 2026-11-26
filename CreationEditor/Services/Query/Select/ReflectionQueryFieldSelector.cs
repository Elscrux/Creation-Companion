using System.Reflection;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Services.Query.Select;

public sealed partial class ReflectionQueryFieldSelector : ReactiveObject, IQueryFieldSelector, IDisposable {
    private readonly MultipleDisposable _disposables = new();

    [Reactive] public partial Type? RecordType { get; set; }
    [Reactive] public partial IQueryField? SelectedField { get; set; }

    public ReflectionQueryFieldSelector() {
        this.WhenAnyValue(x => x.RecordType)
            .SubscribePrimitives(_ => {
                var props = RecordType.GetAllMemberInfos<PropertyInfo>().ToArray();
                var editorIdProperty = props.FirstOrDefault(x => x.Name == "EditorID");
                SelectedField = (editorIdProperty ?? props.FirstOrDefault())?.ToQueryField();
            })
            .DisposeWith(_disposables);
    }

    public QueryFieldSelectorMemento CreateMemento() => new(
        SelectedField is null ? null : new QueryFieldMemento(SelectedField.Name),
        RecordType?.AssemblyQualifiedName ?? string.Empty);

    public void RestoreMemento(QueryFieldSelectorMemento memento) {
        RecordType = Type.GetType(memento.RecordTypeName);

        if (memento.SelectedField is not null) {
            SelectedField = RecordType
                .GetAllMemberInfos<PropertyInfo>()
                .FirstOrDefault(field => field.Name == memento.SelectedField.Name)?
                .ToQueryField();
        }
    }

    public void Dispose() => _disposables.Dispose();
}
