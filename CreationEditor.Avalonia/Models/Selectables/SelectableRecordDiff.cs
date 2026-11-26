using CreationEditor.Avalonia.Models.Record;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.Models.Selectables;

[IReactiveObject]
public sealed partial class SelectableRecordDiff : IReactiveSelectable {
    [Reactive] public partial bool IsSelected { get; set; }
    public required RecordDiff RecordDiff { get; init; }
}
