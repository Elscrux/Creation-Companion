using CreationEditor.Avalonia.Models.Record.Editor;
using ReactiveUI.Primitives;
using Xunit;
namespace CreationEditor.Avalonia.Tests.Record.Editor;

public sealed class EditJournalTests {
    [Fact]
    public void Record_MakesJournalDirty() {
        var journal = new EditJournal();

        Assert.False(journal.IsDirty);
        journal.Record("Test", 1, 2, _ => { });

        Assert.True(journal.IsDirty);
        Assert.True(journal.CanUndo);
        Assert.False(journal.CanRedo);
    }

    [Fact]
    public void Undo_RestoresOldValue() {
        var journal = new EditJournal();
        var value = 1;
        journal.Record("Test", 1, 2, v => value = v);

        journal.Undo();

        Assert.Equal(1, value);
        Assert.False(journal.IsDirty);
        Assert.True(journal.CanRedo);
    }

    [Fact]
    public void Redo_RestoresNewValue() {
        var journal = new EditJournal();
        var value = 1;
        journal.Record("Test", 1, 2, v => value = v);
        journal.Undo();

        journal.Redo();

        Assert.Equal(2, value);
        Assert.True(journal.IsDirty);
        Assert.False(journal.CanRedo);
    }

    [Fact]
    public void ConsecutiveEditsOfSameField_CoalesceToOneStep() {
        var journal = new EditJournal { CoalesceWindow = TimeSpan.FromSeconds(10) };
        var value = 1;
        journal.Record("Test", 1, 2, v => value = v);
        journal.Record("Test", 2, 3, v => value = v);
        journal.Record("Test", 3, 4, v => value = v);

        journal.Undo();

        // One undo step reverts to the value before all edits of the field
        Assert.Equal(1, value);
        Assert.False(journal.CanUndo);
    }

    [Fact]
    public void EditsOfDifferentFields_DoNotCoalesce() {
        var journal = new EditJournal { CoalesceWindow = TimeSpan.FromSeconds(10) };
        var a = 1;
        var b = 10;
        // The setter applies the value itself before recording, like the generated properties do
        journal.Record("A", 1, 2, v => a = (int) v!);
        a = 2;
        journal.Record("B", 10, 20, v => b = (int) v!);
        b = 20;

        journal.Undo();
        Assert.Equal(10, b);
        Assert.Equal(2, a);

        journal.Undo();
        Assert.Equal(1, a);
    }

    [Fact]
    public void NewEdit_ClearsRedoStack() {
        var journal = new EditJournal();
        var value = 1;
        journal.Record("Test", 1, 2, v => value = v);
        journal.Undo();

        journal.Record("Test", 1, 5, v => value = v);

        Assert.False(journal.CanRedo);
    }

    [Fact]
    public void Operations_UndoAndRedoCallbacksRun() {
        var journal = new EditJournal();
        var state = "initial";
        journal.RecordOperation("List", () => state = "initial", () => state = "modified");

        journal.Undo();
        Assert.Equal("initial", state);

        journal.Redo();
        Assert.Equal("modified", state);
    }

    [Fact]
    public void Revert_RaisesNotificationWithFieldId() {
        var journal = new EditJournal();
        var notified = new List<string>();
        journal.RevertNotification = notified.Add;
        journal.Record("Test", 1, 2, _ => { });

        journal.Undo();

        Assert.Equal(["Test"], notified);
    }

    [Fact]
    public void Clear_RemovesAllEdits() {
        var journal = new EditJournal();
        journal.Record("Test", 1, 2, _ => { });
        journal.Undo();

        journal.Clear();

        Assert.False(journal.IsDirty);
        Assert.False(journal.CanUndo);
        Assert.False(journal.CanRedo);
    }

    [Fact]
    public void Changed_FiresOnEveryStateChange() {
        var journal = new EditJournal();
        var changes = 0;
        journal.Changed.SubscribePrimitives(_ => changes++);

        journal.Record("Test", 1, 2, _ => { });
        journal.Undo();
        journal.Redo();
        journal.Clear();

        Assert.Equal(4, changes);
    }

    [Fact]
    public void RecordDuringRevert_IsIgnored() {
        var journal = new EditJournal();
        var value = 1;
        journal.Record("Test", 1, 2, v => {
            value = v;
            // Simulate a setter that records while the journal is reverting
            journal.Record("Nested", 0, 9, _ => { });
        });

        journal.Undo();

        Assert.False(journal.IsDirty);
    }
}

