using System.Collections.ObjectModel;
using CreationEditor.Avalonia.Models.Record.Editor;
using Xunit;
namespace CreationEditor.Avalonia.Tests.Record.Editor;

public sealed class ListEditWireTests {
    private static (ObservableCollection<string> List, List<IRecordEdit> Edits) CreateWire(params string[] initial) {
        var list = new ObservableCollection<string>(initial);
        var edits = new List<IRecordEdit>();
        ListEditWire.Wire(list, "Items", edits.Add);
        return (list, edits);
    }

    [Fact]
    public void Add_ProducesUndoableListEdit() {
        var (list, edits) = CreateWire();

        list.Add("a");
        list.Add("b");

        Assert.Equal(["a", "b"], list);
        Assert.All(edits, e => Assert.IsType<ListRecordEdit>(e));

        var journal = new EditJournal();
        foreach (var edit in edits) {
            edit.RecordInto(journal);
        }

        journal.Undo();
        Assert.Equal(["a"], list);

        journal.Redo();
        Assert.Equal(["a", "b"], list);
    }

    [Fact]
    public void Remove_ProducesUndoableListEdit() {
        var (list, edits) = CreateWire("a", "b", "c");

        list.Remove("b");
        Assert.Equal(["a", "c"], list);

        var journal = new EditJournal();
        foreach (var edit in edits) {
            edit.RecordInto(journal);
        }

        journal.Undo();
        Assert.Equal(["a", "b", "c"], list);

        journal.Redo();
        Assert.Equal(["a", "c"], list);
    }

    [Fact]
    public void Replace_ProducesUndoableListEdit() {
        var (list, edits) = CreateWire("a", "b");

        list[0] = "x";
        Assert.Equal(["x", "b"], list);

        var journal = new EditJournal();
        foreach (var edit in edits) {
            edit.RecordInto(journal);
        }

        journal.Undo();
        Assert.Equal(["a", "b"], list);

        journal.Redo();
        Assert.Equal(["x", "b"], list);
    }

    [Fact]
    public void Move_ProducesUndoableListEdit() {
        var (list, edits) = CreateWire("a", "b", "c");

        list.Move(0, 2);
        Assert.Equal(["b", "c", "a"], list);

        var journal = new EditJournal();
        foreach (var edit in edits) {
            edit.RecordInto(journal);
        }

        journal.Undo();
        Assert.Equal(["a", "b", "c"], list);

        journal.Redo();
        Assert.Equal(["b", "c", "a"], list);
    }

    [Fact]
    public void Clear_ProducesReversibleListEdit() {
        var (list, edits) = CreateWire("a", "b");

        list.Clear();

        var edit = Assert.Single(edits);
        Assert.IsType<ListRecordEdit>(edit);
        Assert.Empty(list);

        var journal = new EditJournal();
        edit.RecordInto(journal);

        journal.Undo();
        Assert.Equal(["a", "b"], list);

        journal.Redo();
        Assert.Empty(list);
    }

    [Fact]
    public void ReplaceWith_ProducesUndoableListEdits() {
        var (list, edits) = CreateWire("a", "b");

        list.ReplaceWith(["x", "y", "z"]);
        Assert.Equal(["x", "y", "z"], list);
        Assert.All(edits, e => Assert.IsType<ListRecordEdit>(e));

        var journal = new EditJournal();
        foreach (var edit in edits) {
            edit.RecordInto(journal);
        }

        while (journal.CanUndo) {
            journal.Undo();
        }
        Assert.Equal(["a", "b"], list);

        while (journal.CanRedo) {
            journal.Redo();
        }
        Assert.Equal(["x", "y", "z"], list);
    }

    [Fact]
    public void ListResetRecordEdit_IntoJournal_TruncatesHistory() {
        var journal = new EditJournal();
        journal.Record("Field", 1, 2, _ => {});
        Assert.True(journal.CanUndo);

        new ListResetRecordEdit("Items").RecordInto(journal);

        Assert.False(journal.CanUndo);
        Assert.False(journal.CanRedo);
        Assert.False(journal.IsDirty);
    }
}
