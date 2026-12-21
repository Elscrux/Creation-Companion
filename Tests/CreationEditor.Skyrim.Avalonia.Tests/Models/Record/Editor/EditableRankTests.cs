using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Services.Strings;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.Subrecord;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Strings;
using Xunit;
namespace CreationEditor.Skyrim.Avalonia.Tests.Models.Record.Editor;

public sealed class EditableRankTests {
    public EditableRankTests() {
        StringLanguage.Set(Language.English);
    }

    private static (EditableFaction Editable, EditJournal Journal) Create() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var faction = new Faction(mod) {
            EditorID = "TestFaction",
            Ranks = [
                new Rank {
                    Number = 0,
                    Title = new GenderedItem<TranslatedString?>("Male0", "Female0"),
                    Insignia = "Alpha",
                },
                new Rank { Number = 1 },
            ],
        };
        var editable = new EditableFaction(faction);
        var journal = new EditJournal();
        journal.Attach(editable);
        return (editable, journal);
    }

    [Fact]
    public void RankEdit_JournalsWithPrefixedFieldId() {
        var (editable, journal) = Create();

        var fieldIds = new List<string>();
        editable.EditRecorded += edit => fieldIds.Add(edit.FieldId ?? "");

        editable.Ranks[0].MaleTitle = "NewMale";

        Assert.True(journal.IsDirty);
        Assert.Equal(["Ranks[0].MaleTitle:English"], fieldIds);
    }

    [Fact]
    public void RankEdit_UndoRedoRestoresValue() {
        var (editable, journal) = Create();

        editable.Ranks[0].MaleTitle = "NewMale";
        editable.Ranks[0].FemaleTitle = "NewFemale";

        journal.Undo();
        Assert.Equal("Female0", editable.Ranks[0].FemaleTitle);
        Assert.Equal("NewMale", editable.Ranks[0].MaleTitle);
        Assert.True(journal.CanRedo);

        journal.Undo();
        Assert.Equal("Male0", editable.Ranks[0].MaleTitle);

        journal.Redo();
        Assert.Equal("NewMale", editable.Ranks[0].MaleTitle);
        Assert.True(journal.CanRedo);

        journal.Redo();
        Assert.Equal("NewFemale", editable.Ranks[0].FemaleTitle);
        Assert.False(journal.CanRedo);
    }

    [Fact]
    public void RankEdit_RaisesPropertyChangedOnUndo() {
        var (editable, journal) = Create();

        editable.Ranks[0].MaleTitle = "NewMale";

        var notified = new List<string>();
        editable.Ranks[0].PropertyChanged += (_, e) => notified.Add(e.PropertyName ?? "");

        journal.Undo();

        Assert.Contains("MaleTitle", notified);
    }

    [Fact]
    public void AddRank_JournalsReversibleListEdit() {
        var (editable, journal) = Create();

        editable.Ranks.Add(new EditableRank());
        Assert.Equal(3, editable.Ranks.Count);

        journal.Undo();
        Assert.Equal(2, editable.Ranks.Count);
        Assert.True(journal.CanRedo);

        journal.Redo();
        Assert.Equal(3, editable.Ranks.Count);
        Assert.False(journal.CanRedo);
    }

    [Fact]
    public void RemoveRank_JournalsReversibleListEdit() {
        var (editable, journal) = Create();

        editable.Ranks.RemoveAt(0);
        Assert.Single(editable.Ranks);

        journal.Undo();
        Assert.Equal(2, editable.Ranks.Count);
        Assert.Equal("Male0", editable.Ranks[0].MaleTitle);

        journal.Redo();
        Assert.Single(editable.Ranks);
    }

    [Fact]
    public void RankTitle_LanguageSwitch_KeepsLanguagesIndependent() {
        var (editable, journal) = Create();

        editable.Ranks[0].MaleTitle = "NewMale";

        StringLanguage.Set(Language.German);
        Assert.Equal("NewMale", editable.Ranks[0].MaleTitle);

        editable.Ranks[0].MaleTitle = "Neuer";
        Assert.Equal("Neuer", editable.Ranks[0].MaleTitle);

        // Undo the German edit, the display falls back to the English string
        journal.Undo();
        Assert.Equal("NewMale", editable.Ranks[0].MaleTitle);
        Assert.True(journal.CanUndo);

        // The English string is untouched
        StringLanguage.Set(Language.English);
        Assert.Equal("NewMale", editable.Ranks[0].MaleTitle);

        // Redo re-applies the German string
        StringLanguage.Set(Language.German);
        journal.Redo();
        Assert.Equal("Neuer", editable.Ranks[0].MaleTitle);
    }

    [Fact]
    public void CopyTo_WritesRanksWithSequentialNumbers() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var faction = new Faction(mod) {
            EditorID = "TestFaction",
            Ranks = [
                new Rank { Number = 5, Title = new GenderedItem<TranslatedString?>("A", "B") },
                new Rank { Number = 9 },
            ],
        };
        var editable = new EditableFaction(faction);

        editable.Ranks[1].Insignia = "Beta";
        var record = editable.ToRecord();

        Assert.Equal(2, record.Ranks.Count);
        Assert.Equal((uint) 0, record.Ranks[0].Number);
        Assert.Equal("A", record.Ranks[0].Title?.Male?.String);
        Assert.Equal("B", record.Ranks[0].Title?.Female?.String);
        Assert.Equal((uint) 1, record.Ranks[1].Number);
        Assert.Equal("Beta", record.Ranks[1].Insignia);
        Assert.Null(record.Ranks[1].Title);
    }
}
