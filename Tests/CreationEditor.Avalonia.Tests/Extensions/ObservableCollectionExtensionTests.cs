using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;
using Xunit;
namespace CreationEditor.Avalonia.Tests.Extensions;

public sealed class ObservableCollectionExtensionTests {
    /// <summary>Drains the dispatcher including background priority, where the AvaloniaScheduler posts its work.</summary>
    private static void PumpDispatcher() => Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);

    [AvaloniaFact]
    public void ToObservableCollection_PopulatesFromReplayedInitialValue() {
        var signal = new ReplaySignal<IReadOnlyList<int>>(1);
        signal.OnNext(Enumerable.Range(0, 22).ToArray());

        using var disposables = new MultipleDisposable();
        var collection = signal.ToObservableCollection(disposables);

        PumpDispatcher();

        Assert.Equal(22, collection.Count);
    }

    [AvaloniaFact]
    public void ToObservableCollection_PopulatesOnFirstEmissionWithoutReplay() {
        var signal = new ReplaySignal<IReadOnlyList<int>>(1);

        using var disposables = new MultipleDisposable();
        var collection = signal.ToObservableCollection(disposables);

        PumpDispatcher();
        Assert.Empty(collection);

        signal.OnNext([1, 2, 3]);
        PumpDispatcher();
        Assert.Equal([1, 2, 3], collection);

        signal.OnNext([2, 3, 4]);
        PumpDispatcher();
        Assert.Equal([2, 3, 4], collection);
    }
}
