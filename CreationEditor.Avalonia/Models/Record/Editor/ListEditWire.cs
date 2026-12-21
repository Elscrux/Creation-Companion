using System.Collections.ObjectModel;
using System.Collections.Specialized;
namespace CreationEditor.Avalonia.Models.Record.Editor;

/// <summary>
/// Converts collection changes of a list into reversible edit events.
/// Reset changes, e.g. from Clear, do not carry the previous contents, so the previous state is
/// restored from a tracked mirror of the list instead of truncating the undo history.
/// </summary>
public static class ListEditWire {
    /// <summary>
    /// Subscribes the list and raises a reversible edit for every change.
    /// </summary>
    /// <param name="list">List to observe</param>
    /// <param name="fieldId">Id of the list, usually the property name</param>
    /// <param name="raise">Callback that receives the edit of each change</param>
    public static void Wire<T>(ObservableCollection<T> list, string fieldId, Action<IRecordEdit> raise)
        where T : notnull {
        var mirror = new List<T>(list);
        list.CollectionChanged += (_, e) => {
            if (e.Action == NotifyCollectionChangedAction.Reset) {
                var previous = mirror.ToArray();
                var current = list.ToArray();
                raise(new ListRecordEdit(fieldId,
                    () => list.ReplaceWith(previous),
                    () => list.ReplaceWith(current)));
            } else {
                raise(ToEdit(e, fieldId, list));
            }

            mirror.Clear();
            mirror.AddRange(list);
        };
    }

    private static IRecordEdit ToEdit<T>(NotifyCollectionChangedEventArgs e, string fieldId, ObservableCollection<T> list) => e.Action switch {
        NotifyCollectionChangedAction.Add => new ListRecordEdit(fieldId,
            () => RemoveAt(list, e.NewStartingIndex, e.NewItems!.Count),
            () => InsertRange(list, e.NewStartingIndex, e.NewItems!.Cast<T>())),

        NotifyCollectionChangedAction.Remove => new ListRecordEdit(fieldId,
            () => InsertRange(list, e.OldStartingIndex, e.OldItems!.Cast<T>()),
            () => RemoveAt(list, e.OldStartingIndex, e.OldItems!.Count)),

        NotifyCollectionChangedAction.Replace => new ListRecordEdit(fieldId,
            () => ReplaceRange(list, e.OldStartingIndex, e.OldItems!.Cast<T>()),
            () => ReplaceRange(list, e.NewStartingIndex, e.NewItems!.Cast<T>())),

        NotifyCollectionChangedAction.Move => new ListRecordEdit(fieldId,
            () => list.Move(e.NewStartingIndex, e.OldStartingIndex),
            () => list.Move(e.OldStartingIndex, e.NewStartingIndex)),

        _ => new ListResetRecordEdit(fieldId),
    };

    private static void RemoveAt<T>(ObservableCollection<T> list, int index, int count) {
        for (var i = 0; i < count; i++) {
            list.RemoveAt(index);
        }
    }

    private static void InsertRange<T>(ObservableCollection<T> list, int index, IEnumerable<T> items) {
        var i = index;
        foreach (var item in items) {
            list.Insert(i++, item);
        }
    }

    private static void ReplaceRange<T>(ObservableCollection<T> list, int index, IEnumerable<T> items) {
        var newItems = items.ToArray();
        RemoveAt(list, index, newItems.Length);
        InsertRange(list, index, newItems);
    }
}
