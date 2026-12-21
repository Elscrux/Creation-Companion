using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Xunit;
namespace CreationEditor.Skyrim.Avalonia.Tests.Models.Record.Editor;

public sealed class EditableFactionNestedTests {
    private static Faction CreateFaction() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        return new Faction(mod) {
            EditorID = "TestFaction",
            Flags = Faction.FactionFlag.Vendor | Faction.FactionFlag.TrackCrime,
            CrimeValues = new CrimeValues { Arrest = false },
        };
    }

    [Fact]
    public void NestedEdit_JournalsWithPrefixedFieldId() {
        var faction = CreateFaction();
        var editable = new EditableFaction(faction);
        var journal = new EditJournal();
        journal.Attach(editable);

        var fieldIds = new List<string>();
        editable.EditRecorded += edit => fieldIds.Add(edit.FieldId ?? "");

        editable.CrimeValues.Arrest = true;

        Assert.True(journal.IsDirty);
        Assert.True(journal.CanUndo);
        Assert.Equal(["CrimeValues.Arrest"], fieldIds);
    }

    [Fact]
    public void NestedEdit_UndoRestoresValue() {
        var faction = CreateFaction();
        var editable = new EditableFaction(faction);
        var journal = new EditJournal();
        journal.Attach(editable);

        editable.CrimeValues.Arrest = true;
        journal.Undo();

        Assert.False(editable.CrimeValues.Arrest);
        Assert.True(journal.CanRedo);
    }

    [Fact]
    public void NestedUndo_RaisesPropertyChangedOnChild() {
        var faction = CreateFaction();
        var editable = new EditableFaction(faction);
        var journal = new EditJournal();
        journal.Attach(editable);

        editable.CrimeValues.Arrest = true;

        var notified = new List<string>();
        editable.CrimeValues.PropertyChanged += (_, e) => notified.Add(e.PropertyName ?? "");

        journal.Undo();

        // The journal revert routes through the parent RaiseFieldChanged down to the child,
        // so bindings on CrimeValues.Arrest update
        Assert.Contains("Arrest", notified);
    }

    [Fact]
    public void NestedEdit_RaisesPropertyChangedOnChild() {
        var faction = CreateFaction();
        var editable = new EditableFaction(faction);

        var notified = new List<string>();
        editable.CrimeValues.PropertyChanged += (_, e) => notified.Add(e.PropertyName ?? "");

        editable.CrimeValues.Arrest = true;

        Assert.Contains("Arrest", notified);
    }

    [Fact]
    public void NestedEdit_IsCopiedToRecord() {
        var faction = CreateFaction();
        var editable = new EditableFaction(faction);

        editable.CrimeValues.Arrest = true;
        editable.CrimeValues.Murder = 500;
        editable.VendorValues.StartHour = 8;

        var record = editable.ToRecord();

        Assert.True(record.CrimeValues?.Arrest);
        Assert.Equal((ushort) 500, record.CrimeValues?.Murder);
        Assert.Equal((ushort) 8, record.VendorValues?.StartHour);
    }

    [Fact]
    public void NestedReplace_JournalsWholeObject() {
        var faction = CreateFaction();
        var editable = new EditableFaction(faction);
        var journal = new EditJournal();
        journal.Attach(editable);

        var fieldIds = new List<string>();
        editable.EditRecorded += edit => fieldIds.Add(edit.FieldId ?? "");

        editable.CrimeValues = new EditableFaction.EditableCrimeValues(new CrimeValues { Arrest = true });

        Assert.Equal(["CrimeValues"], fieldIds);

        journal.Undo();

        Assert.False(editable.CrimeValues.Arrest);
    }
}
