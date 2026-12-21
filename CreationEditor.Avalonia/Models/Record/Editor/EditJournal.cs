using CreationEditor.Avalonia.Models.Mod.Editor;
using Mutagen.Bethesda.Plugins.Records;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;
namespace CreationEditor.Avalonia.Models.Record.Editor;

public sealed class EditJournal : IEditJournal {
    /// <summary>
    /// A recorded edit that knows how to reapply itself in both directions.
    /// </summary>
    private interface IEntry {
        string FieldId { get; }
        DateTime Timestamp { get; }
        void Replay(bool isUndo);
    }

    private sealed record FieldEntry<T>(string FieldId, T OldValue, T NewValue, Action<T> Apply, DateTime Timestamp) : IEntry {
        public void Replay(bool isUndo) => Apply(isUndo ? OldValue : NewValue);
    }

    private sealed record OperationEntry(string FieldId, Action Undo, Action Redo, DateTime Timestamp) : IEntry {
        public void Replay(bool isUndo) {
            if (isUndo) {
                Undo();
            } else {
                Redo();
            }
        }
    }

    private readonly List<IEntry> _undoStack = [];
    private readonly List<IEntry> _redoStack = [];
    private readonly Signal<RxVoid> _changed = new();
    private bool _isReverting;

    public TimeSpan CoalesceWindow { get; set; } = TimeSpan.FromSeconds(1);
    public Action<string>? RevertNotification { get; set; }
    public IObservable<RxVoid> Changed => _changed;

    public bool IsDirty => _undoStack.Count > 0;
    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;

    /// <summary>
    /// Subscribes the journal to the reversible edits of the given editable record.
    /// Edits raised while the journal replays an undo or redo are ignored.
    /// </summary>
    /// <param name="record">Editable record to observe</param>
    /// <returns>Disposable that detaches the journal from the record</returns>
    public IDisposable Attach<TMajorRecord>(IEditableRecord<TMajorRecord> record)
        where TMajorRecord : class, IMajorRecord {
        record.EditRecorded += OnEdit;
        RevertNotification = record.RaiseFieldChanged;
        return new ActionDisposable(() => {
            record.EditRecorded -= OnEdit;
            RevertNotification = null;
        });

        void OnEdit(IRecordEdit edit) {
            if (_isReverting) return;

            edit.RecordInto(this);
        }
    }

    public void Record<T>(string fieldId, T oldValue, T newValue, Action<T> apply) {
        if (_isReverting) return;

        _redoStack.Clear();
        if (_undoStack.Count > 0 && _undoStack[^1] is FieldEntry<T> last && last.FieldId == fieldId
         && DateTime.Now - last.Timestamp < CoalesceWindow) {
            // Merge into the previous step, keeping the value from before the edits started
            _undoStack[^1] = last with { NewValue = newValue, Timestamp = DateTime.Now };
        } else {
            _undoStack.Add(new FieldEntry<T>(fieldId, oldValue, newValue, apply, DateTime.Now));
        }

        OnChanged();
    }

    public void RecordOperation(string fieldId, Action undo, Action redo) {
        if (_isReverting) return;

        _redoStack.Clear();
        _undoStack.Add(new OperationEntry(fieldId, undo, redo, DateTime.Now));
        OnChanged();
    }

    public void Undo() {
        if (_undoStack.Count == 0) return;

        var entry = _undoStack[^1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        ApplyEntry(entry, true);
        _redoStack.Add(entry);
        OnChanged();
    }

    public void Redo() {
        if (_redoStack.Count == 0) return;

        var entry = _redoStack[^1];
        _redoStack.RemoveAt(_redoStack.Count - 1);
        ApplyEntry(entry, false);
        _undoStack.Add(entry);
        OnChanged();
    }

    public void Clear() {
        _undoStack.Clear();
        _redoStack.Clear();
        OnChanged();
    }

    private void ApplyEntry(IEntry entry, bool isUndo) {
        _isReverting = true;
        try {
            entry.Replay(isUndo);
            RevertNotification?.Invoke(entry.FieldId);
        } finally {
            _isReverting = false;
        }
    }

    private void OnChanged() => _changed.OnNext(RxVoid.Default);
}
