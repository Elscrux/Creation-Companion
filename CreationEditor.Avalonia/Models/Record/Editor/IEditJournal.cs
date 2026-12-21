using CreationEditor.Avalonia.Models.Mod.Editor;
using Mutagen.Bethesda.Plugins.Records;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.Models.Record.Editor;

/// <summary>
/// Records edits of an editable record to support undo and redo.
/// Field edits are coalesced per field within a time window, list operations are recorded as discrete steps.
/// </summary>
public interface IEditJournal {
    /// <summary>
    /// True if there is at least one recorded edit that is not reverted.
    /// </summary>
    bool IsDirty { get; }

    /// <summary>
    /// True if there is an edit that can be undone.
    /// </summary>
    bool CanUndo { get; }

    /// <summary>
    /// True if there is a reverted edit that can be redone.
    /// </summary>
    bool CanRedo { get; }

    /// <summary>
    /// Time window in which consecutive edits of the same field are merged into a single undo step.
    /// </summary>
    TimeSpan CoalesceWindow { get; set; }

    /// <summary>
    /// Called after an edit was reverted or redone, with the changed field id, so the editable record can raise change notifications.
    /// </summary>
    Action<string>? RevertNotification { get; set; }

    /// <summary>
    /// Record a field edit. The apply callback must set the field to the value passed to it.
    /// </summary>
    /// <param name="fieldId">Id of the changed field, usually the property name</param>
    /// <param name="oldValue">Value of the field before the edit</param>
    /// <param name="newValue">Value of the field after the edit</param>
    /// <param name="apply">Callback that sets the field to the given value</param>
    void Record<T>(string fieldId, T oldValue, T newValue, Action<T> apply);

    /// <summary>
    /// Record a discrete operation, e.g. a list manipulation.
    /// </summary>
    /// <param name="fieldId">Id of the changed field, usually the property name</param>
    /// <param name="undo">Callback that reverts the operation</param>
    /// <param name="redo">Callback that reapplies the operation</param>
    void RecordOperation(string fieldId, Action undo, Action redo);

    /// <summary>
    /// Revert the most recent edit.
    /// </summary>
    void Undo();

    /// <summary>
    /// Reapply the most recently reverted edit.
    /// </summary>
    void Redo();

    /// <summary>
    /// Clear all recorded edits, e.g. after saving.
    /// </summary>
    void Clear();

    /// <summary>
    /// Subscribes the journal to the reversible edits of the given editable record.
    /// Edits raised while the journal replays an undo or redo are ignored.
    /// </summary>
    /// <param name="record">Editable record to observe</param>
    /// <returns>Disposable that detaches the journal from the record</returns>
    IDisposable Attach<TMajorRecord>(IEditableRecord<TMajorRecord> record)
        where TMajorRecord : class, IMajorRecord;

    /// <summary>
    /// Emits whenever the journal state changed, e.g. after an edit was recorded, undone or redone.
    /// </summary>
    IObservable<RxVoid> Changed { get; }
}
