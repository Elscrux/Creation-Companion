using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Assets;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Skyrim.Assets;
using Mutagen.Bethesda.Strings;
using Xunit;
namespace CreationEditor.Skyrim.Avalonia.Tests.Models.Record.Editor;

/// <summary>
/// Roundtrips records through the editable layer into binary and back,
/// so saving never spills subrecords or values that the record did not carry.
/// </summary>
public sealed class EditableBookRoundtripTests {
    private static SkyrimMod CreateMod(Action<Book>? configure = null) {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var book = new Book(mod) {
            EditorID = "TestBook",
            Name = new TranslatedString(Language.English, "Test Book"),
            BookText = new TranslatedString(Language.English, "Original"),
            Description = new TranslatedString(Language.English, "A description"),
            Value = 50,
            Weight = 1.5f,
        };
        configure?.Invoke(book);
        mod.Books.Add(book);
        return mod;
    }

    private static byte[] Write(SkyrimMod mod) {
        using var stream = new MemoryStream();
        mod.WriteToBinary(stream);
        return stream.ToArray();
    }

    private static SkyrimMod Import(byte[] bytes) {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.esp");
        try {
            File.WriteAllBytes(path, bytes);
            return SkyrimMod.CreateFromBinary(new ModPath(ModKey.FromName(Path.GetFileName(path), ModType.Plugin), path), SkyrimRelease.SkyrimSE);
        } finally {
            File.Delete(path);
        }
    }

    private static void UndoAll(EditJournal journal) {
        while (journal.CanUndo) {
            journal.Undo();
        }
    }

    [Fact]
    public void Roundtrip_KeepsRecordsUnchanged() {
        var mod = CreateMod();
        var bytes = Write(mod);

        var imported = Import(bytes);

        Assert.Equal(bytes, Write(imported));
    }

    [Fact]
    public void CopyTo_WithoutTeaching_KeepsRecordUnchanged() {
        var mod = CreateMod();
        var original = Write(mod);

        var book = mod.Books.Single();
        var editable = new EditableBook(book);
        editable.CopyTo(book);

        Assert.Equal(original, Write(mod));
    }

    [Fact]
    public void CopyTo_WithTeachesSkill_KeepsRecordUnchanged() {
        var mod = CreateMod(book => book.Teaches = new BookSkill { Skill = Skill.Smithing });
        var original = Write(mod);

        var book = mod.Books.Single();
        var editable = new EditableBook(book);
        editable.CopyTo(book);

        Assert.Equal(original, Write(mod));
    }

    [Fact]
    public void CopyTo_WithKeywords_KeepsRecordUnchanged() {
        var mod = CreateMod();
        var keyword = new Keyword(mod) { EditorID = "TestKeyword" };
        mod.Books.Single().Keywords = [keyword.ToLink()];
        var original = Write(mod);

        var book = mod.Books.Single();
        var editable = new EditableBook(book);
        editable.CopyTo(book);

        Assert.Equal(original, Write(mod));
    }

    [Fact]
    public void CopyTo_WithTeachesSpell_KeepsRecordUnchanged() {
        var mod = CreateMod(book => book.Teaches = new BookSpell {
            Spell = new FormLink<ISpellGetter>(FormKey.Factory("000800:TestMod.esp")),
        });
        var original = Write(mod);

        var book = mod.Books.Single();
        var editable = new EditableBook(book);
        editable.CopyTo(book);

        Assert.Equal(original, Write(mod));
    }

    [Fact]
    public void CopyTo_AfterEditAndUndo_KeepsRecordUnchanged() {
        var mod = CreateMod();
        var original = Write(mod);

        var book = mod.Books.Single();
        var editable = new EditableBook(book);
        var journal = new EditJournal();
        journal.Attach(editable);

        editable.SetBookTextString(Language.English, "Changed");
        editable.SetDescriptionString(Language.English, "Another description");
        editable.TeachesOption = BookTeaches.Skill;
        editable.Model.File = new AssetLink<SkyrimModelAssetType>("meshes/test.nif");

        UndoAll(journal);
        editable.CopyTo(book);

        Assert.Equal(original, Write(mod));
    }
}
