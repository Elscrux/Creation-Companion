using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Assets;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Skyrim.Assets;
using Mutagen.Bethesda.Strings;
using Xunit;
namespace CreationEditor.Skyrim.Avalonia.Tests.Models.Record.Editor;

public sealed class EditableBookEditTests {
    private static EditableBook CreateBook() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        return new EditableBook(new Book(mod) {
            EditorID = "TestBook",
            BookText = new TranslatedString(Language.English, "Original"),
        });
    }

    [Fact]
    public void SetBookTextString_JournalsAndUndoes() {
        var editable = CreateBook();
        var journal = new EditJournal();
        journal.Attach(editable);

        var fieldIds = new List<string>();
        editable.EditRecorded += edit => fieldIds.Add(edit.FieldId ?? "");

        editable.SetBookTextString(Language.English, "Changed");

        Assert.Equal("Changed", editable.BookText.GetLanguageStringOrDefault(Language.English));
        Assert.Equal(["BookText:English"], fieldIds);

        journal.Undo();

        Assert.Equal("Original", editable.BookText.GetLanguageStringOrDefault(Language.English));
    }

    [Fact]
    public void SetBookTextString_SameValue_DoesNotJournal() {
        var editable = CreateBook();
        var journal = new EditJournal();
        journal.Attach(editable);

        editable.SetBookTextString(Language.English, "Original");

        Assert.False(journal.IsDirty);
    }

    [Fact]
    public void SetDescriptionString_JournalsAndUndoes() {
        var editable = CreateBook();
        var journal = new EditJournal();
        journal.Attach(editable);

        editable.SetDescriptionString(Language.English, "A description");

        Assert.Equal("A description", editable.Description?.GetLanguageStringOrDefault(Language.English));

        journal.Undo();

        Assert.Null(editable.Description?.GetLanguageStringOrDefault(Language.English));
    }

    [Fact]
    public void TeachesOption_JournalsAndUndoes() {
        var editable = CreateBook();
        var journal = new EditJournal();
        journal.Attach(editable);

        editable.TeachesOption = BookTeaches.Skill;

        Assert.True(journal.IsDirty);
        Assert.Equal(BookTeaches.Skill, editable.TeachesOption);

        journal.Undo();

        Assert.Equal(BookTeaches.Nothing, editable.TeachesOption);
    }

    [Fact]
    public void BookSpellFormKey_JournalsAndUndoes() {
        var editable = CreateBook();
        var journal = new EditJournal();
        journal.Attach(editable);

        var formKey = FormKey.Factory("000123:TestMod.esp");
        editable.BookSpellFormKey = formKey;

        Assert.Equal(formKey, editable.BookSpellFormKey);

        journal.Undo();

        Assert.Equal(FormKey.Null, editable.BookSpellFormKey);
    }

    [Fact]
    public void InventoryArtFormKey_JournalsAndUndoes() {
        var editable = CreateBook();
        var journal = new EditJournal();
        journal.Attach(editable);

        var formKey = FormKey.Factory("000456:TestMod.esp");
        editable.InventoryArtFormKey = formKey;

        Assert.Equal(formKey, editable.InventoryArtFormKey);

        journal.Undo();

        Assert.Equal(FormKey.Null, editable.InventoryArtFormKey);
    }

    [Fact]
    public void ModelFile_JournalsAndUndoes() {
        var editable = CreateBook();
        var journal = new EditJournal();
        journal.Attach(editable);

        var fieldIds = new List<string>();
        editable.EditRecorded += edit => fieldIds.Add(edit.FieldId ?? "");

        editable.Model.File = new AssetLink<SkyrimModelAssetType>("meshes/test.nif");

        Assert.Equal("meshes/test.nif", editable.Model.File.GivenPath);
        Assert.Equal(["Model.File"], fieldIds);

        journal.Undo();

        // A fresh Book's Model.File defaults to an empty AssetLink (non-nullable Mutagen property),
        // so undo restores that empty link rather than null.
        Assert.NotNull(editable.Model.File);
        Assert.Equal(string.Empty, editable.Model.File.GivenPath);
    }

    [Fact]
    public void ModelFile_SameValue_DoesNotJournal() {
        var editable = CreateBook();
        editable.Model.File = new AssetLink<SkyrimModelAssetType>("meshes/test.nif");

        var journal = new EditJournal();
        journal.Attach(editable);

        editable.Model.File = new AssetLink<SkyrimModelAssetType>("meshes/test.nif");

        Assert.False(journal.IsDirty);
    }
}
