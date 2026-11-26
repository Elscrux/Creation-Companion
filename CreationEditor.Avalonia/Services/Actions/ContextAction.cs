using Avalonia.Controls;
using Avalonia.Input;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.Services.Actions;

public sealed record ContextAction(
    Func<SelectedListContext, bool> IsVisible,
    int Priority,
    ContextActionGroup Group,
    ReactiveCommand<SelectedListContext, RxVoid>? Command,
    Func<SelectedListContext, MenuItem> MenuItemFactory,
    Func<KeyGesture?>? HotKeyFactory = null,
    bool IsPrimary = false,
    ContextActionParent? Parent = null);
