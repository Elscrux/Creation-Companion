using Avalonia.Controls;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.Command;

public static class WindowCommands {
    public static readonly ReactiveCommand<Window?, RxVoid> Close =
        ReactiveCommand.Create<Window?>(window => window?.Close());
}
