using System.ComponentModel;
using CreationEditor.Avalonia.Models.Mod.Editor;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Services.Environment;
using CreationEditor.Services.Mutagen.Record;
using Mutagen.Bethesda.Plugins.Records;
using ReactiveMarbles.ObservableEvents;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.Services.Record.Editor;

public enum RecordUpdateReason {
    /**
     * Record was updated via the editor.
     */
    Edit,
    /**
     * Record was updated by going to a state in the saved history.
     */
    History,
    /**
     * Record was updated by an external source.
     */
    External,
}

public sealed record RecordUpdate<TMajorRecord>(TMajorRecord Record, RecordUpdateReason Reason)
    where TMajorRecord : class, IMajorRecordGetter;

public interface IRecordEditorCore : IReactiveObject, IMultipleDisposables {
    ReactiveCommand<RxVoid, RxVoid> SaveCommand { get; }
    ReactiveCommand<RxVoid, RxVoid> UndoCommand { get; }
    ReactiveCommand<RxVoid, RxVoid> RedoCommand { get; }

    ILinkCacheProvider LinkCacheProvider { get; }
}

public interface IRecordEditorCore<TEditableRecord, TMajorRecord, TMajorRecordGetter> : IRecordEditorCore
    where TEditableRecord : class, IEditableRecord<TMajorRecord>, TMajorRecord
    where TMajorRecord : class, IMajorRecordInternal, TMajorRecordGetter
    where TMajorRecordGetter : class, IMajorRecordGetter {
    RecordEditorHistory<TEditableRecord, TMajorRecord, TMajorRecordGetter> RecordEditorHistory { get; }
    RecordEditorValidator<TEditableRecord, TMajorRecord, TMajorRecordGetter> RecordEditorValidator { get; }
    TMajorRecord Record { get; set; }
    TEditableRecord EditableRecord { get; set; }
    IObservable<RecordUpdate<TMajorRecordGetter>> RecordChanged { get; }
}

public sealed class EditableRecordConverter<TEditableRecord, TMajorRecord, TMajorRecordGetter>(
    Func<TMajorRecordGetter, TEditableRecord> convertToEditable,
    Func<TEditableRecord, TMajorRecord> convertToRecord)
    where TEditableRecord : class, IEditableRecord<TMajorRecord>, TMajorRecord
    where TMajorRecord : class, IMajorRecordInternal, TMajorRecordGetter
    where TMajorRecordGetter : class, IMajorRecordGetter {
    public TMajorRecord ConvertToRecord(TEditableRecord editableRecord) => convertToRecord(editableRecord);
    public TEditableRecord ConvertToEditable(TMajorRecordGetter majorRecord) => convertToEditable(majorRecord);
}

public sealed partial class RecordEditorCore<TEditableRecord, TMajorRecord, TMajorRecordGetter>
    : ViewModel, IRecordEditorCore<TEditableRecord, TMajorRecord, TMajorRecordGetter>
    where TEditableRecord : class, IEditableRecord<TMajorRecord>, TMajorRecord
    where TMajorRecord : class, IMajorRecordInternal, TMajorRecordGetter
    where TMajorRecordGetter : class, IMajorRecordGetter {
    private readonly EditableRecordConverter<TEditableRecord, TMajorRecord, TMajorRecordGetter> _convertEditableRecord;
    private readonly IRecordController _recordController;
    private readonly IRecordEditorController _recordEditorController;
    public RecordEditorHistory<TEditableRecord, TMajorRecord, TMajorRecordGetter> RecordEditorHistory { get; }
    public RecordEditorValidator<TEditableRecord, TMajorRecord, TMajorRecordGetter> RecordEditorValidator { get; }
    public ILinkCacheProvider LinkCacheProvider { get; }

    public TMajorRecord Record { get; set; }
    [Reactive] public partial TEditableRecord EditableRecord { get; set; }

    private readonly Signal<RecordUpdate<TMajorRecordGetter>> _recordChanged = new();
    public IObservable<RecordUpdate<TMajorRecordGetter>> RecordChanged => _recordChanged;

    public ReactiveCommand<RxVoid, RxVoid> UndoCommand => RecordEditorHistory.UndoCommand;
    public ReactiveCommand<RxVoid, RxVoid> RedoCommand => RecordEditorHistory.RedoCommand;
    public ReactiveCommand<IDatedItem<TMajorRecordGetter>, RxVoid> ApplyRecordHistory => RecordEditorHistory.SetToStateCommand;

    public RecordEditorCore(
        TMajorRecord record,
        Func<IRecordEditorCore<TEditableRecord, TMajorRecord, TMajorRecordGetter>, RecordEditorValidator<TEditableRecord, TMajorRecord, TMajorRecordGetter>>
            recordEditorValidatorFactory,
        EditableRecordConverter<TEditableRecord, TMajorRecord, TMajorRecordGetter> convertEditableRecord,
        IRecordController recordController,
        IRecordEditorController recordEditorController,
        ILinkCacheProvider linkCacheProvider) {
        _convertEditableRecord = convertEditableRecord;
        _recordController = recordController;
        _recordEditorController = recordEditorController;

        Record = record;
        EditableRecord = convertEditableRecord.ConvertToEditable(Record);

        LinkCacheProvider = linkCacheProvider;
        RecordEditorValidator = recordEditorValidatorFactory(this);
        RecordEditorHistory = new RecordEditorHistory<TEditableRecord, TMajorRecord, TMajorRecordGetter>(this,
            r => {
                EditableRecord = convertEditableRecord.ConvertToEditable(r);
                UpdateRecord(RecordUpdateReason.History);
            });

        this.WhenAnyValueUnsafe(x => x.EditableRecord)
            .SubscribePrimitives(editableRecord => {
                (editableRecord as INotifyPropertyChanged).Events().PropertyChanged
                    .SubscribePrimitives(_ => UpdateRecord(RecordUpdateReason.Edit));
                // todo, merge all nested fields (or forward them via the EditableRecord implementation?) .Merge((editableRecord.NestedRecord as INotifyPropertyChanged).Events().PropertyChanged)
            })
            .DisposeWith(Disposables);

        recordController.RecordInActiveModChanged
            .OfType<TMajorRecordGetter>()
            .Where(r => r.FormKey == Record.FormKey)
            .SubscribePrimitives(r => {
                EditableRecord = convertEditableRecord.ConvertToEditable(r);
                UpdateRecord(RecordUpdateReason.External);
            })
            .DisposeWith(Disposables);
    }

    [ReactiveCommand]
    private void Save() {
        _recordController.RegisterUpdate(Record, () => EditableRecord.CopyTo(Record));
        _recordEditorController.CloseEditor(EditableRecord);
    }

    private void UpdateRecord(RecordUpdateReason reason) {
        _recordChanged.OnNext(new RecordUpdate<TMajorRecordGetter>(_convertEditableRecord.ConvertToRecord(EditableRecord), reason));
    }
}
