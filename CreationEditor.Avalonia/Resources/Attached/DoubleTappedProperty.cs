using System.Windows.Input;
using Avalonia;
using Avalonia.Input;
using Avalonia.Interactivity;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.Attached;

/// <summary>
/// Container class for attached properties. Must inherit from <see cref="AvaloniaObject"/>.
/// </summary>
public sealed partial class DoubleTappedProperty : AvaloniaObject {
    [GeneratedAttachedProperty] public static partial ICommand GetCommand(AvaloniaObject element);
    [GeneratedAttachedProperty] public static partial object GetCommandParameter(AvaloniaObject element);

    static DoubleTappedProperty() {
        CommandProperty.Changed
            .SubscribePrimitives(args => HandleCommandChanged(args.Sender, args.NewValue.GetValueOrDefault<ICommand>()));
    }

    private static void HandleCommandChanged(AvaloniaObject element, ICommand? commandValue) {
        if (element is Interactive interactElem) {
            if (commandValue is not null) {
                interactElem.AddHandler(InputElement.DoubleTappedEvent, DoubleTappedEventHandler);
            } else {
                interactElem.RemoveHandler(InputElement.DoubleTappedEvent, DoubleTappedEventHandler);
            }
        }

        void DoubleTappedEventHandler(object? sender, TappedEventArgs tappedEventArgs) {
            var commandParameter = interactElem.GetValue(CommandParameterProperty);
            if (commandValue?.CanExecute(commandParameter) is true) {
                commandValue.Execute(commandParameter);
            }
        }
    }
}
