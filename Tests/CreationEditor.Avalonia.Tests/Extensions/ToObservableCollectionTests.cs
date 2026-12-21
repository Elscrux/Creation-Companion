using Avalonia.Headless.XUnit;
using DynamicData;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;
using Xunit;
namespace CreationEditor.Avalonia.Tests.Extensions;

public sealed class ToObservableCollectionTests {
    [AvaloniaFact]
    public void ToObservableCollection_WithSelector_MaintainsCollection() {
        var source = new SourceList<string>();
        source.AddRange(["a", "b", "c"]);
        using var disposables = new MultipleDisposable();

        var collection = source.Connect().ToObservableCollection(x => x.Length, disposables);

        Assert.Equal([1, 1, 1], collection);
        source.Add("dddd");
        Assert.Equal([1, 1, 1, 4], collection);
        source.RemoveAt(0);
        Assert.Equal([1, 1, 4], collection);
        source.ReplaceAt(0, "eee");
        Assert.Equal([3, 1, 4], collection);
        source.Move(2, 0);
        Assert.Equal([4, 3, 1], collection);
        source.Clear();
        source.AddRange(["x", "yy"]);
        Assert.Equal([1, 2], collection);
    }

    [AvaloniaFact]
    public void ToObservableCollection_WithSelector_ExposesTransformedChanges() {
        var source = new SourceList<string>();
        source.Add("a");
        using var disposables = new MultipleDisposable();

        var collection = source.Connect().ToObservableCollection(x => x.Length, disposables, out var changes);

        var received = new List<int>();
        using var subscription = changes.SubscribePrimitives(set => received.AddRange(set.Select(c => c.Item.Current)));

        // A late subscriber receives the current state of the collection
        Assert.Equal([1], received);
        source.Add("bb");
        Assert.Equal([1, 2], received);
        Assert.Equal([1, 2], collection);
    }

    [AvaloniaFact]
    public void ToObservableCollection_FromEnumerable_DetectsReorder() {
        var source = new BehaviorSignal<IEnumerable<int>>([1, 2, 3]);
        using var disposables = new MultipleDisposable();

        var collection = source.ToObservableCollection(disposables);
        Assert.Equal([1, 2, 3], collection);

        source.OnNext([3, 1, 2]);
        Assert.Equal([3, 1, 2], collection);
    }

    [AvaloniaFact]
    public void ToObservableCollection_FromEnumerable_DetectsDuplicateChanges() {
        var source = new BehaviorSignal<IEnumerable<int>>([1, 1, 2]);
        using var disposables = new MultipleDisposable();

        var collection = source.ToObservableCollection(disposables);
        Assert.Equal([1, 1, 2], collection);

        source.OnNext([1, 2]);
        Assert.Equal([1, 2], collection);
    }

    [AvaloniaFact]
    public void ToObservableCollection_FromEnumerableWithKey_DetectsReorder() {
        var source = new BehaviorSignal<IEnumerable<string>>(["a", "b", "c"]);
        using var disposables = new MultipleDisposable();

        var collection = source.ToObservableCollection(x => x, disposables);
        Assert.Equal(["a", "b", "c"], collection);

        source.OnNext(["c", "a", "b"]);
        Assert.Equal(["c", "a", "b"], collection);
    }

    [AvaloniaFact]
    public void ToObservableCollection_FromEnumerableWithKeyAndSelector_DetectsReorder() {
        var source = new BehaviorSignal<IEnumerable<string>>(["a", "b", "c"]);
        using var disposables = new MultipleDisposable();

        var collection = source.ToObservableCollection(x => x, x => x.Length, disposables);
        Assert.Equal([1, 1, 1], collection);

        source.OnNext(["c", "a", "b"]);
        Assert.Equal([1, 1, 1], collection);
    }
}
