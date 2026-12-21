using Avalonia.Input;
using CreationEditor.Avalonia.Models.Mod.Editor;
using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Services.Environment;
using CreationEditor.Services.Mutagen.Record;
using Mutagen.Bethesda.Plugins.Records;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
namespace CreationEditor.Avalonia.Services.Record.Editor;

public interface IRecordEditorSession : IReactiveObject, IMultipleDisposables {
    /// <summary>
    /// The record of the mod. It is only updated when the session is saved.
    /// </summary>
    IMajorRecord Record { get; }

    ReactiveCommand<RxVoid, RxVoid> SaveCommand { get; }
    ReactiveCommand<RxVoid, RxVoid> UndoCommand { get; }
    ReactiveCommand<RxVoid, RxVoid> RedoCommand { get; }
    ILinkCacheProvider LinkCacheProvider { get; }

    /// <summary>
    /// Default actions of every record editor: undo, redo and save.
    /// </summary>
    IEnumerable<RecordEditorAction> DefaultActions { get; }

    /// <summary>
    /// Emits a copy of the current local record state whenever it changed. The state is not saved to the mod.
    /// </summary>
    IObservable<IMajorRecordGetter> LocalRecordChanged { get; }

    /// <summary>
    /// Returns a copy of the current local record state. The state is not saved to the mod.
    /// </summary>
    /// <returns>A copy of the current local record state</returns>
    IMajorRecordGetter GetLocalRecord();
}

public interface IRecordEditorSession<TEditableRecord, TMajorRecord, TMajorRecordGetter> : IRecordEditorSession
    where TEditableRecord : class, IEditableRecord<TMajorRecord>, TMajorRecord
    where TMajorRecord : class, IMajorRecordInternal, TMajorRecordGetter
    where TMajorRecordGetter : class, IMajorRecordGetter {
    /// <summary>
    /// The record of the mod. It is only updated when the session is saved.
    /// </summary>
    new TMajorRecord Record { get; }

    /// <summary>
    /// The local working copy of the record that all edits are applied to.
    /// </summary>
    TEditableRecord EditableRecord { get; }

    /// <summary>
    /// Journal that records all edits of the editable record for undo and redo.
    /// </summary>
    IEditJournal Journal { get; }

    /// <summary>
    /// True if there are unsaved edits.
    /// </summary>
    IObservable<bool> IsDirty { get; }

    /// <summary>
    /// True if the record was deleted in the mod while the editor was open. Saving is blocked in that case.
    /// </summary>
    IObservable<bool> IsRecordDeleted { get; }

    /// <summary>
    /// Emits a copy of the current local record state whenever it changed. The state is not saved to the mod.
    /// </summary>
    new IObservable<TMajorRecordGetter> LocalRecordChanged { get; }
}

public sealed partial class RecordEditorSession<TEditableRecord, TMajorRecord, TMajorRecordGetter> : ViewModel,
    IRecordEditorSession<TEditableRecord, TMajorRecord, TMajorRecordGetter>
    where TEditableRecord : class, IEditableRecord<TMajorRecord>, TMajorRecord
    where TMajorRecord : class, IMajorRecordInternal, TMajorRecordGetter
    where TMajorRecordGetter : class, IMajorRecordGetter {
    private readonly IRecordController _recordController;
    private readonly Func<TEditableRecord, TMajorRecordGetter> _convertToRecord;
    private readonly Signal<bool> _canSave = new();
    private readonly Signal<bool> _canUndo = new();
    private readonly Signal<bool> _canRedo = new();
    private readonly Signal<bool> _isDirty = new();
    private readonly Signal<bool> _isRecordDeleted = new();
    private readonly ReplaySignal<TMajorRecordGetter> _localRecordChanged = new();
    private bool _deleted;

    IMajorRecord IRecordEditorSession.Record => Record;
    public TMajorRecord Record { get; }
    public TEditableRecord EditableRecord { get; }
    public IEditJournal Journal { get; }
    public ILinkCacheProvider LinkCacheProvider { get; }

    public IObservable<bool> IsDirty => _isDirty;
    public IObservable<bool> IsRecordDeleted => _isRecordDeleted;
    IObservable<IMajorRecordGetter> IRecordEditorSession.LocalRecordChanged => _localRecordChanged;
    public IObservable<TMajorRecordGetter> LocalRecordChanged => _localRecordChanged;

    public IEnumerable<RecordEditorAction> DefaultActions { get; }

    public ReactiveCommand<RxVoid, RxVoid> SaveCommand { get; }
    public ReactiveCommand<RxVoid, RxVoid> UndoCommand { get; }
    public ReactiveCommand<RxVoid, RxVoid> RedoCommand { get; }

    public RecordEditorSession(
        TMajorRecord record,
        Func<TMajorRecordGetter, TEditableRecord> convertToEditable,
        Func<TEditableRecord, TMajorRecordGetter> convertToRecord,
        IRecordController recordController,
        ILinkCacheProvider linkCacheProvider) {
        _recordController = recordController;
        _convertToRecord = convertToRecord;

        Record = record;
        EditableRecord = convertToEditable(record);
        Journal = new EditJournal();
        Journal.Attach(EditableRecord).DisposeWith(Disposables);
        LinkCacheProvider = linkCacheProvider;

        Journal.Changed
            .SubscribePrimitives(OnJournalChanged)
            .DisposeWith(Disposables);

        SaveCommand = ReactiveCommand.Create(Save, _canSave);
        UndoCommand = ReactiveCommand.Create(Journal.Undo, _canUndo);
        RedoCommand = ReactiveCommand.Create(Journal.Redo, _canRedo);

        DefaultActions = [
            new RecordEditorAction("RecordEditor.Undo", "Undo", UndoCommand, new KeyGesture(Key.Z, KeyModifiers.Control)),
            new RecordEditorAction("RecordEditor.Redo", "Redo", RedoCommand, new KeyGesture(Key.Y, KeyModifiers.Control)),
            new RecordEditorAction("RecordEditor.RedoShift", "Redo", RedoCommand, new KeyGesture(Key.Z, KeyModifiers.Control | KeyModifiers.Shift)),
            new RecordEditorAction("RecordEditor.Save", "Save", SaveCommand, new KeyGesture(Key.S, KeyModifiers.Control)),
        ];

        _recordController.RecordDeleted
            .Where(x => x.Record.FormKey == Record.FormKey)
            .SubscribePrimitives(_ => {
                _deleted = true;
                _isRecordDeleted.OnNext(true);
                UpdateSaveState();
            })
            .DisposeWith(Disposables);

        // Publish the initial state
        UpdateSaveState();
        _canUndo.OnNext(Journal.CanUndo);
        _canRedo.OnNext(Journal.CanRedo);
        _localRecordChanged.OnNext(GetLocalRecordT());
    }

    private void OnJournalChanged() {
        _canUndo.OnNext(Journal.CanUndo);
        _canRedo.OnNext(Journal.CanRedo);
        _isDirty.OnNext(Journal.IsDirty);
        _localRecordChanged.OnNext(GetLocalRecordT());
        UpdateSaveState();
    }

    public IMajorRecordGetter GetLocalRecord() => _convertToRecord(EditableRecord);
    private TMajorRecordGetter GetLocalRecordT() => _convertToRecord(EditableRecord);

    private void UpdateSaveState() => _canSave.OnNext(Journal.IsDirty && !_deleted);

    private void Save() {
        _recordController.RegisterUpdate(Record, () => EditableRecord.CopyTo(Record));
        Journal.Clear();
    }
}
