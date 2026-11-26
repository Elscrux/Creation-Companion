using Avalonia;
using Mutagen.Bethesda.Plugins;
namespace CreationEditor.Avalonia.Attached.DragDrop;

public sealed partial class FormLinkDragDrop : AvaloniaObject, ICustomDragDropData<IFormLinkIdentifier> {
    [GeneratedAttachedProperty] public static partial Func<object?, IFormLinkIdentifier>? GetGetFormLink(AvaloniaObject element);
    [GeneratedAttachedProperty] public static partial Action<IFormLinkIdentifier>? GetSetFormLink(AvaloniaObject element);
    [GeneratedAttachedProperty] public static partial Func<IFormLinkIdentifier, bool>? GetCanSetFormLink(AvaloniaObject element);

    public static string Data => "FormLink";
    public static Func<object?, IFormLinkIdentifier>? GetData(AvaloniaObject obj) => GetGetFormLink(obj);
    public static Action<IFormLinkIdentifier>? GetSetData(AvaloniaObject obj) => GetSetFormLink(obj);
    public static Func<IFormLinkIdentifier, bool>? GetCanSetData(AvaloniaObject obj) => GetCanSetFormLink(obj);
}
