using System.Windows.Input;
using Avalonia.Input;
using CreationEditor.Avalonia.ViewModels.Record.Editor;
namespace CreationEditor.Avalonia.Services.Record.Editor;

/// <summary>
/// An action that is available in a record editor, optionally bound to a hotkey.
/// Hotkeys are scoped to the editor control and consumed there, they do not spill to global handlers.
/// </summary>
/// <param name="Id">Unique id of the action</param>
/// <param name="Label">Display label of the action</param>
/// <param name="Command">Command to execute</param>
/// <param name="HotKey">Hotkey that triggers the action while the editor is active</param>
public sealed record RecordEditorAction(string Id, string Label, ICommand Command, KeyGesture? HotKey = null);

/// <summary>
/// Provides actions for record editors.
/// Implemented as independent services registered in DI, each deciding which editors it can provide actions for.
/// </summary>
public interface IRecordEditorActionsProvider {
    /// <summary>
    /// Whether this provider has actions for the given editor.
    /// </summary>
    /// <param name="editor">Editor to check for</param>
    /// <returns>True if this provider can provide actions for the editor</returns>
    bool CanProvide(IRecordEditorVM editor);

    /// <summary>
    /// Actions for the given editor. Only called when <see cref="CanProvide"/> returned true.
    /// </summary>
    /// <param name="editor">Editor to provide actions for</param>
    /// <returns>Actions available in the editor</returns>
    IEnumerable<RecordEditorAction> GetActions(IRecordEditorVM editor);
}
