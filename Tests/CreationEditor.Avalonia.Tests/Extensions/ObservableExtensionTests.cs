using Avalonia.Headless.XUnit;
using DynamicData;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using Xunit;
namespace CreationEditor.Avalonia.Tests.Extensions;

public sealed class ObservableExtensionTests {
    [AvaloniaFact]
    public void WrapInProgressMarker_FlagsWorkWhilePipelineProcesses() {
        var source = new BehaviorSignal<int>(0);
        var values = new List<int>();

        using var subscription = source
            .WrapInProgressMarker(x => x.Select(v => v * 2), out var isWorking)
            .SubscribePrimitives(values.Add);

        var states = new List<bool>();
        using var busySubscription = isWorking.SubscribePrimitives(states.Add);

        source.OnNext(1);
        source.OnNext(2);

        Assert.Equal([0, 2, 4], values);
        Assert.False(states[^1]);
    }

    [AvaloniaFact]
    public void WrapInProgressMarker_ReturnsToFalseWhenFilterEmitsEmptyChangeSets() {
        var cache = new SourceCache<Item, int>(x => x.Id);

        using var subscription = cache
            .Connect()
            .WrapInProgressMarker(x => x.Filter(_ => false, false), out IObservable<bool> isFiltering)
            .SubscribePrimitives();

        var states = new List<bool>();
        using var busySubscription = isFiltering.SubscribePrimitives(states.Add);

        cache.AddOrUpdate(new Item(1));

        Assert.False(states[^1]);
    }

    [AvaloniaFact]
    public void WrapInProgressMarker_StaysTrueWhenPipelineDropsEmission() {
        var source = new BehaviorSignal<int>(0);

        using var subscription = source
            .WrapInProgressMarker(x => x.Select(_ => Signal.Empty<int>()).SwitchTo(), out var isWorking)
            .SubscribePrimitives();

        var states = new List<bool>();
        using var busySubscription = isWorking.SubscribePrimitives(states.Add);

        source.OnNext(1);

        // The wrapped pipeline never emits, so the marker cannot know the work is done
        Assert.True(states[^1]);
    }

    public sealed record Item(int Id);
}
