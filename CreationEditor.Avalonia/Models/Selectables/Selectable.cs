using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.Models.Selectables;

[IReactiveObject]
public partial class Selectable<T> : IReactiveSelectable {
    [Reactive] public partial bool IsSelected { get; set; }
    public required T Value { get; init; }
}
