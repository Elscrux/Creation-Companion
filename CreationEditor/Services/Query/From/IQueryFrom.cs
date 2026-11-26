using CreationEditor.Core;
using CreationEditor.Services.Query.Select;
using Mutagen.Bethesda.Plugins.Records;
using ReactiveUI;
namespace CreationEditor.Services.Query.From;

public sealed record QueryFromMemento(QueryFieldMemento? SelectedItem);

public interface IQueryFrom : IReactiveObject, IMementoProvider<QueryFromMemento>, IMementoReceiver<QueryFromMemento> {
    QueryFromItem? SelectedItem { get; set; }
    IList<QueryFromItem> Items { get; }

    IEnumerable<IMajorRecordGetter> GetRecords();
}
