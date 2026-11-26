using System.Collections;
using CreationEditor.Avalonia.Services.Record.Provider;
using DynamicData;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.ViewModels.Record.List;

public sealed class RecordSelectionVM : ViewModel {
    public IRecordProvider RecordProvider { get; }

    public IEnumerable? Records { get; }

    public IObservable<bool> IsBusy { get; }

    public RecordSelectionVM(
        IRecordProvider recordProvider) {
        RecordProvider = recordProvider.DisposeWith(Disposables);

        Records = RecordProvider.RecordCache
            .Connect()
            .SubscribeOn(RxSchedulers.TaskpoolScheduler)
            .WrapInProgressMarker(
                x => x.Filter(RecordProvider.Filter, false),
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
}
