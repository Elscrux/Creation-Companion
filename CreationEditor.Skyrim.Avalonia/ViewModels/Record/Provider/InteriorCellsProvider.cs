using CreationEditor.Avalonia.Services.Record.Provider;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Services.Filter;
using CreationEditor.Services.Mutagen.Record;
using CreationEditor.Services.Mutagen.References;
using DynamicData;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
namespace CreationEditor.Skyrim.Avalonia.ViewModels.Record.Provider;

public sealed class InteriorCellsProvider : ViewModel, IRecordProvider<IReferencedRecord<ICellGetter>> {
    private readonly IReferenceService _referenceService;
    private readonly MultipleDisposable _referencesDisposable = new();

    public IRecordBrowserSettings RecordBrowserSettings { get; }
    public IEnumerable<Type> RecordTypes { get; } = [typeof(ICellGetter)];
    public SourceCache<IReferencedRecord, FormKey> RecordCache { get; } = new(x => x.Record.FormKey);

    public IObservable<Func<IReferencedRecord, bool>> Filter { get; }
    public IObservable<bool> IsBusy { get; }

    public InteriorCellsProvider(
        IRecordController recordController,
        IReferenceService referenceService,
        IRecordBrowserSettings recordBrowserSettings) {
        _referenceService = referenceService;
        RecordBrowserSettings = recordBrowserSettings;

        Filter = IRecordProvider<IReferencedRecord>.DefaultFilter(RecordBrowserSettings);

        RecordBrowserSettings.ModScopeProvider.LinkCacheChanged
            .ObserveOnTaskpool()
            .WrapInProgressMarker(x => x.Do(UpdateRecordCache), out var isBusy)
            .SubscribePrimitives()
            .DisposeWith(_referencesDisposable);

        IsBusy = isBusy;

        recordController.WinningRecordChanged
            .Merge(recordController.RecordCreated)
            .SubscribePrimitives(x => {
                if (x.Record is not ICellGetter cell) return;

                if (RecordCache.TryGetValue(cell.FormKey, out var listRecord)) {
                    // Modify value
                    listRecord.Record = cell;
                } else {
                    // Check if cell exists in current scope
                    if ((cell.Flags & Cell.Flag.IsInteriorCell) == 0) return;

                    // Create new entry
                    referenceService.GetReferencedRecord(cell, out var outListRecord).DisposeWith(_referencesDisposable);
                    listRecord = outListRecord;
                }

                // Force update
                RecordCache.AddOrUpdate(listRecord);
            })
            .DisposeWith(_referencesDisposable);

        recordController.WinningRecordDeleted
            .SubscribePrimitives(x => {
                if (x.Record is not ICellGetter cell) return;

                RecordCache.RemoveKey(cell.FormKey);
            })
            .DisposeWith(_referencesDisposable);
    }

    private void UpdateRecordCache(ILinkCache linkCache) {
        _referencesDisposable.Clear();

        RecordCache.Clear();
        RecordCache.Edit(updater => {
            foreach (var cell in linkCache.PriorityOrder.WinningOverrides<ICellGetter>()) {
                if ((cell.Flags & Cell.Flag.IsInteriorCell) == 0) continue;

                _referenceService.GetReferencedRecord(cell, out var referencedRecord).DisposeWith(_referencesDisposable);

                updater.AddOrUpdate(referencedRecord);
            }
        });
    }

    protected override void Dispose(bool disposing) {
        base.Dispose(disposing);

        _referencesDisposable.Dispose();
        RecordCache.Clear();
        RecordCache.Dispose();
    }
}
