using CreationEditor.Avalonia.Models.Mod.Editor;
using CreationEditor.Services.Mutagen.Record;
using DynamicData;
using DynamicData.Binding;
using Mutagen.Bethesda.Plugins.Records;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.Services.Record.Editor;

public sealed class RecordEditorValidator<TEditableRecord, TMajorRecord, TMajorRecordGetter>
    where TEditableRecord : class, IEditableRecord<TMajorRecord>, TMajorRecord
    where TMajorRecord : class, IMajorRecordInternal, TMajorRecordGetter
    where TMajorRecordGetter : class, IMajorRecordGetter {
    private readonly IRecordValidator _recordValidator;

    private readonly SourceCache<string, string> _errors = new(static x => x);
    public IObservableCollection<string> Errors { get; }

    public RecordEditorValidator(
        IRecordEditorSession<TEditableRecord, TMajorRecord, TMajorRecordGetter> session,
        IRecordValidator recordValidator) {
        _recordValidator = recordValidator;

        Errors = _errors
            .Connect()
            .ToObservableCollection(session.Disposables);

        session.LocalRecordChanged
            .ObserveOnTaskpool()
            .SubscribePrimitives(UpdateValidation)
            .DisposeWith(session.Disposables);
    }

    private void UpdateValidation(TMajorRecordGetter record) {
        var errors = _recordValidator.Validate(record).ToList();
        _errors.Edit(updater => {
            updater.Clear();
            foreach (var error in errors) {
                updater.AddOrUpdate(error);
            }
        });
    }
}
