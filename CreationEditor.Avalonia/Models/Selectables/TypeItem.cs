using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.Models.Selectables;

[IReactiveObject]
public sealed partial class TypeItem : IReactiveSelectable {
    [Reactive] public partial bool IsSelected { get; set; }
    public required Type Type { get; init; }
}
