using ReactiveUI;
using ReactiveUI.Primitives;
using Sortable.Avalonia;
namespace CreationEditor.Avalonia.Command;

public static class SortableCommands {
    public static readonly ReactiveCommand<SortableUpdateEventArgs, RxVoid> UpdateCommand
        = ReactiveCommand.Create<SortableUpdateEventArgs>(e => e.ApplyUpdateMutation());
    public static readonly ReactiveCommand<SortableDropEventArgs, RxVoid> DropCommand
        = ReactiveCommand.Create<SortableDropEventArgs>(e => e.ApplyDropMutation());
}
