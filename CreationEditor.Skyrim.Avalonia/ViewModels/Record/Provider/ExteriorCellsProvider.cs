using CreationEditor.Avalonia.Services.Record.Provider;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Services.Environment;
using CreationEditor.Services.Filter;
using CreationEditor.Services.Mutagen.Record;
using CreationEditor.Services.Mutagen.References;
using DynamicData;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Skyrim.Avalonia.ViewModels.Record.Provider;

public sealed partial class ExteriorCellsProvider : ViewModel, IRecordProvider<IReferencedRecord<ICellGetter>> {
    private readonly MultipleDisposable _referencesDisposable = new();
    private readonly ILinkCacheProvider _linkCacheProvider;
    private readonly IReferenceService _referenceService;

    public IRecordBrowserSettings RecordBrowserSettings { get; }
    public IEnumerable<Type> RecordTypes { get; } = [typeof(ICellGetter)];
    public SourceCache<IReferencedRecord, FormKey> RecordCache { get; } = new(x => x.Record.FormKey);

    [Reactive] public partial FormKey WorldspaceFormKey { get; set; }
    [Reactive] public partial bool ShowWildernessCells { get; set; }

    public IObservable<Func<IReferencedRecord, bool>> Filter { get; }
    public IObservable<bool> IsBusy { get; }

    public ExteriorCellsProvider(
        ILinkCacheProvider linkCacheProvider,
        IReferenceService referenceService,
        IRecordController recordController,
        IRecordBrowserSettings recordBrowserSettings) {
        _linkCacheProvider = linkCacheProvider;
        _referenceService = referenceService;
        RecordBrowserSettings = recordBrowserSettings;
        ShowWildernessCells = true;
        Filter = RecordBrowserSettings.SettingsChanged
            .Merge(this.WhenAnyValue(x => x.ShowWildernessCells).Void())
            .Select(_ => new Func<IReferencedRecord, bool>(record =>
                (ShowWildernessCells || !record.Record.EditorID.IsNullOrEmpty()) && RecordBrowserSettings.Filter(record.Record)))
            .Replay(1)
            .RefCount();

        RecordBrowserSettings.ModScopeProvider.LinkCacheChanged
            .CombineLatest(
                this.WhenAnyValue(x => x.WorldspaceFormKey),
                (linkCache, worldspaceFormKey) => (linkCache, worldspaceFormKey))
            .ThrottleMedium()
            .ObserveOnTaskpool()
            .WrapInProgressMarker(
                x => x.Do(s => UpdateRecordCache(s.linkCache, s.worldspaceFormKey)),
                out var isBusy)
            .SubscribePrimitives()
            .DisposeWith(_referencesDisposable);

        IsBusy = isBusy;

        recordController.WinningRecordChanged
            .Merge(recordController.RecordCreated)
            .SubscribePrimitives(x => UpdateRecord(x.Record, x.Mod))
            .DisposeWith(_referencesDisposable);

        recordController.WinningRecordDeleted
            .SubscribePrimitives(x => RemoveRecord(x.Record, x.Mod))
            .DisposeWith(_referencesDisposable);
    }

    private void UpdateRecordCache(ILinkCache linkCache, FormKey worldspaceFormKey) {
        _referencesDisposable.Clear();

        RecordCache.Clear();
        RecordCache.Edit(updater => {
            foreach (var cell in linkCache.EnumerateAllCells(worldspaceFormKey)) {
                _referenceService.GetReferencedRecord(cell, out var referencedRecord).DisposeWith(_referencesDisposable);

                updater.AddOrUpdate(referencedRecord);
            }
        });
    }

    private void UpdateRecord(IMajorRecordGetter record, IModGetter mod) {
        if (record is not ICellGetter cell) return;

        if (RecordCache.TryGetValue(cell.FormKey, out var listRecord)) {
            // Modify value
            listRecord.Record = cell;

            // Force update
            RecordCache.AddOrUpdate(listRecord);
            return;
        }

        // Check if cell exists in current scope
        if ((cell.Flags & Cell.Flag.IsInteriorCell) != 0) return;
        if (!_linkCacheProvider.LinkCache.TryResolveSimpleContext<ICellGetter>(cell.FormKey, out var cellContext)) return;
        if (cellContext.Parent?.Record is not IWorldspaceGetter worldspace) return;
        if (worldspace.FormKey != WorldspaceFormKey) return;

        // Create new entry
        _referenceService.GetReferencedRecord(cell, out var outListRecord).DisposeWith(_referencesDisposable);
        listRecord = outListRecord;

        // Force update
        RecordCache.AddOrUpdate(listRecord);
    }

    private void RemoveRecord(IMajorRecordGetter record, IModGetter mod) {
        if (record is not ICellGetter cell) return;

        RecordCache.RemoveKey(cell.FormKey);
    }

    protected override void Dispose(bool disposing) {
        base.Dispose(disposing);

        _referencesDisposable.Dispose();
        RecordCache.Clear();
        RecordCache.Dispose();
    }
}
