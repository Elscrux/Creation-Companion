using System.Collections;
using Avalonia.Controls;
using CreationEditor.Avalonia.Services.Actions;
using CreationEditor.Avalonia.Services.Record.Provider;
using CreationEditor.Services.Environment;
using CreationEditor.Services.Mutagen.References;
using DynamicData;
using DynamicData.Binding;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.ViewModels.Record.List;

[IReactiveObject]
public sealed partial class RecordListVM : ViewModel, IRecordListVM {
    private readonly ILinkCacheProvider _linkCacheProvider;
    public IEnumerable? Records { get; }

    public IRecordProvider RecordProvider { get; }
    [Reactive] public partial IReferencedRecord? SelectedRecord { get; set; }
    public IContextMenuProvider ContextMenuProvider { get; }

    public IObservableCollection<DataGridColumn> Columns { get; } = new ObservableCollectionExtended<DataGridColumn>();

    public IObservable<bool> IsBusy { get; }

    private readonly Dictionary<Type, object> _settings = new();

    public RecordListVM(
        IRecordProvider recordProvider,
        ILinkCacheProvider linkCacheProvider,
        IContextMenuProvider contextMenuProvider,
        IObservable<Func<IReferencedRecord, bool>>? customFilter = null) {
        _linkCacheProvider = linkCacheProvider;
        RecordProvider = recordProvider.DisposeWith(Disposables);
        ContextMenuProvider = contextMenuProvider;

        Records = RecordProvider.RecordCache
            .Connect()
            .SubscribeOn(RxSchedulers.TaskpoolScheduler)
            .WrapInProgressMarker(
                x => {
                    var observable = x.Filter(RecordProvider.Filter, false);
                    if (customFilter is not null) observable = observable.Filter(customFilter, false);
                    return observable;
                },
                out var isFiltering)
            .ToObservableCollection(Disposables);

        IsBusy = isFiltering
            .CombineLatest(
                RecordProvider.IsBusy,
                (filtering, busy) => filtering || busy)
            .ObserveOnGui()
            .Replay(1)
            .RefCount();
    }

    [ReactiveCommand]
    private void Primary(SelectedListContext context) {
        ContextMenuProvider.ExecutePrimary(context);
    }

    public SelectedListContext GetRecordListContext(IReadOnlyList<IReferencedRecord> referencedRecords) {
        return new SelectedListContext(
            referencedRecords
                .Select(x => {
                    var modKey = _linkCacheProvider.LinkCache.GetWinningOverrideModKey(x.Record);
                    return new RecordContext(modKey, x);
                })
                .WhereNotNull()
                .ToArray(),
            [],
            RecordProvider.RecordTypes.ToList(),
            _settings);
    }

    public IRecordListVM AddSetting<T>(T t) {
        if (t is not null) _settings.Add(typeof(T), t);
        return this;
    }
}
