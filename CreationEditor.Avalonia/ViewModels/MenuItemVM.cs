using Avalonia.Input;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.ViewModels;

public sealed class MenuItemVM(
    string header,
    IReadOnlyList<MenuItemVM> children,
    object? icon = null,
    KeyGesture? hotKey = null,
    ReactiveCommand<RxVoid, RxVoid>? openCommand = null) {
    public string Header { get; } = header;
    public IReadOnlyList<MenuItemVM> Children { get; } = children;
    public object? Icon { get; } = icon;
    public KeyGesture? HotKey { get; } = hotKey;
    public string? InputGesture => HotKey?.ToString();
    public ReactiveCommand<RxVoid, RxVoid>? OpenCommand { get; } = openCommand;
}
