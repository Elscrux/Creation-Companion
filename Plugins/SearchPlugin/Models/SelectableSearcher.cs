using CreationEditor.Avalonia.Models.Selectables;
using ReactiveUI.SourceGenerators;
namespace SearchPlugin.Models;

[IReactiveObject]
public sealed partial class SelectableSearcher : IReactiveSelectable {
    public required ITextSearcherDefinition Searcher { get; init; }
    [Reactive] public partial bool IsSelected { get; set; }
}
