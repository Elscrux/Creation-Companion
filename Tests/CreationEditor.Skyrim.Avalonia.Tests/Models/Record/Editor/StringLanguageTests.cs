using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Services.Strings;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Strings;
using Xunit;
namespace CreationEditor.Skyrim.Avalonia.Tests.Models.Record.Editor;

/// <summary>
/// Language aware translated string wrappers: edits journal with language suffixed field ids,
/// undo entries stay independent per language and all wrappers refresh on language switches.
/// </summary>
public sealed class StringLanguageTests {
    public StringLanguageTests() {
        StringLanguage.Set(Language.English);
    }

    private static (EditableBook Editable, EditJournal Journal, List<string> FieldIds) CreateBook() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var book = new Book(mod) {
            EditorID = "TestBook",
            Name = new TranslatedString(Language.English, "Test Book"),
            BookText = new TranslatedString(Language.English, "Original"),
        };
        var editable = new EditableBook(book);
        var journal = new EditJournal();
        journal.Attach(editable);
        var fieldIds = new List<string>();
        editable.EditRecorded += edit => fieldIds.Add(edit.FieldId ?? "");
        return (editable, journal, fieldIds);
    }

    [Fact]
    public void Edit_WithCurrentLanguage_JournalsWithLanguageFieldId() {
        var (editable, journal, fieldIds) = CreateBook();

        editable.BookTextStr = "Changed";

        Assert.Equal("Changed", editable.BookTextStr);
        Assert.Equal(["BookText:English"], fieldIds);
        Assert.True(journal.CanUndo);

        journal.Undo();
        Assert.Equal("Original", editable.BookTextStr);
        Assert.True(journal.CanRedo);
    }

    [Fact]
    public void LanguageSwitch_KeepsUndoEntriesIndependent() {
        var (editable, journal, _) = CreateBook();

        editable.BookTextStr = "English Text";
        StringLanguage.Set(Language.German);
        editable.BookTextStr = "Deutscher Text";

        // Undo the German edit: the German string is gone, the display falls back to English
        journal.Undo();
        Assert.Equal("English Text", editable.BookTextStr);
        Assert.True(journal.CanUndo);

        // Undo the English edit
        journal.Undo();
        Assert.Equal("Original", editable.BookTextStr);
        Assert.False(journal.CanUndo);

        // Redo restores both edits in reverse order, each writing its own language
        journal.Redo();
        Assert.Equal("English Text", editable.BookTextStr);
        Assert.True(journal.CanRedo);

        journal.Redo();
        Assert.Equal("Deutscher Text", editable.BookTextStr);
        Assert.False(journal.CanRedo);

        // The English string was never touched by the German edit
        StringLanguage.Set(Language.English);
        Assert.Equal("English Text", editable.BookTextStr);
    }

    [Fact]
    public void Switch_MissingLanguage_ShowsEnglishFallback() {
        var (editable, _, _) = CreateBook();

        StringLanguage.Set(Language.German);

        Assert.Equal("Original", editable.BookTextStr);
        Assert.Equal("Test Book", editable.NameStr);
    }

    [Fact]
    public void Edit_MissingLanguage_CreatesLanguageString() {
        var (editable, _, _) = CreateBook();

        StringLanguage.Set(Language.German);
        editable.NameStr = "Deutsches Buch";

        StringLanguage.Set(Language.English);
        Assert.Equal("Test Book", editable.NameStr);

        StringLanguage.Set(Language.German);
        Assert.Equal("Deutsches Buch", editable.NameStr);
    }

    [Fact]
    public void LanguageSwitch_RaisesPropertyChangedForAllTranslatedWrappers() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var book = new Book(mod) { EditorID = "TestBook", Name = new TranslatedString(Language.English, "Test Book") };
        var editableBook = new EditableBook(book);
        var faction = new Faction(mod) { EditorID = "TestFaction" };
        var editableFaction = new EditableFaction(faction);

        var notifiedBook = new List<string?>();
        var notifiedFaction = new List<string?>();
        editableBook.PropertyChanged += (_, e) => notifiedBook.Add(e.PropertyName);
        editableFaction.PropertyChanged += (_, e) => notifiedFaction.Add(e.PropertyName);

        StringLanguage.Set(Language.German);

        Assert.Contains("NameStr", notifiedBook);
        Assert.Contains("BookTextStr", notifiedBook);
        Assert.Contains("DescriptionStr", notifiedBook);
        Assert.Contains("NameStr", notifiedFaction);
    }

    [Fact]
    public void Roundtrip_WithGermanText_KeepsRecordUnchanged() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var book = new Book(mod) {
            EditorID = "TestBook",
            Name = new TranslatedString(Language.English, "Test Book"),
            BookText = new TranslatedString(Language.English, "Original"),
        };
        mod.Books.Add(book);
        var editable = new EditableBook(book);

        StringLanguage.Set(Language.German);
        editable.BookTextStr = "Deutscher Text";
        editable.CopyTo(book);

        using var stream = new MemoryStream();
        mod.WriteToBinary(stream);
        var bytes = stream.ToArray();

        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.esp");
        try {
            File.WriteAllBytes(path, bytes);
            var imported = SkyrimMod.CreateFromBinary(
                new ModPath(ModKey.FromName(Path.GetFileName(path), ModType.Plugin), path),
                SkyrimRelease.SkyrimSE);
            using var stream2 = new MemoryStream();
            imported.WriteToBinary(stream2);
            Assert.Equal(bytes, stream2.ToArray());
        } finally {
            File.Delete(path);
        }

        // The German text is the only change, English is untouched
        Assert.Equal("Original", editable.BookText.GetLanguageStringOrDefault(Language.English));
        Assert.Equal("Deutscher Text", editable.BookText.GetLanguageStringOrDefault(Language.German));
    }
}
