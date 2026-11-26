using System.Collections;
using CreationEditor.Avalonia.Models.Selectables;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.Command;

public static class SelectableCommand {
    public static readonly ReactiveCommand<IEnumerable?, RxVoid> SelectAll =
        ReactiveCommand.Create<IEnumerable?>(selectables => {
            if (selectables is null) return;

            foreach (var selectable in selectables.Cast<IReactiveSelectable>()) {
                selectable.IsSelected = true;
            }
        });

    public static readonly ReactiveCommand<IEnumerable?, RxVoid> UnselectAll =
        ReactiveCommand.Create<IEnumerable?>(selectables => {
            if (selectables is null) return;

            foreach (var selectable in selectables.Cast<IReactiveSelectable>()) {
                selectable.IsSelected = false;
            }
        });

    public static readonly ReactiveCommand<IEnumerable?, RxVoid> ToggleAll =
        ReactiveCommand.Create<IEnumerable?>(selectables => {
            if (selectables is null) return;

            foreach (var selectable in selectables.Cast<IReactiveSelectable>()) {
                selectable.IsSelected = !selectable.IsSelected;
            }
        });
}
