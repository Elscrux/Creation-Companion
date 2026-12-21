using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent2;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Avalonia.Views.Record.Picker;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Xunit;
namespace CreationEditor.Skyrim.Avalonia.Tests.Views.Record.Picker;

public sealed class FormLinkListEditorTests {
    private static EditableBook CreateBook() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var keyword = new Keyword(mod) { EditorID = "TestKeyword" };
        return new EditableBook(new Book(mod) {
            EditorID = "TestBook",
            Keywords = [keyword.ToLink()],
        });
    }

    [Fact]
    public void Items_SyncsRows() {
        var editable = CreateBook();
        var editor = new FormLinkListEditor { Items = editable.Keywords };

        Assert.Single(editor.Rows);
        Assert.Equal(editable.Keywords[0].FormKey, editor.Rows[0].FormKey);
    }

    [Fact]
    public void RowEdit_ReplacesItemAndJournals() {
        var editable = CreateBook();
        var journal = new EditJournal();
        journal.Attach(editable);
        var editor = new FormLinkListEditor { Items = editable.Keywords };

        var newFormKey = FormKey.Factory("000123:TestMod.esp");
        editor.Rows[0].FormKey = newFormKey;

        Assert.Equal(newFormKey, ((IFormKeyGetter) editable.Keywords[0]).FormKey);
        Assert.True(journal.IsDirty);

        journal.Undo();

        Assert.Equal(editable.Keywords[0].FormKey, editor.Rows[0].FormKey);
        Assert.NotEqual(newFormKey, ((IFormKeyGetter) editable.Keywords[0]).FormKey);
    }

    [Fact]
    public void AddRow_AppendsEmptyLinkAndJournals() {
        var editable = CreateBook();
        var journal = new EditJournal();
        journal.Attach(editable);
        var editor = new FormLinkListEditor { Items = editable.Keywords };

        editor.AddRow();

        Assert.Equal(2, editable.Keywords.Count);
        Assert.True(editable.Keywords[1].IsNull);
        Assert.True(journal.IsDirty);

        journal.Undo();

        Assert.Single(editable.Keywords);
        Assert.Single(editor.Rows);
    }

    [Fact]
    public void RemoveRow_RemovesItemAndJournals() {
        var editable = CreateBook();
        var journal = new EditJournal();
        journal.Attach(editable);
        var editor = new FormLinkListEditor { Items = editable.Keywords };

        editor.RemoveRow(editor.Rows[0]);

        Assert.Empty(editable.Keywords);
        Assert.Empty(editor.Rows);
        Assert.True(journal.IsDirty);

        journal.Undo();

        Assert.Single(editable.Keywords);
        Assert.Single(editor.Rows);
    }

    [Fact]
    public void RemoveShortcut_ShowsDeleteButtonPerRow() {
        var editable = CreateBook();
        var editor = new FormLinkListEditor { Items = editable.Keywords };

        var window = new Window {
            Content = editor,
            Styles = {
                new Fluent2Theme(),
                new StyleInclude(new Uri("avares://CreationEditor.Avalonia")) {
                    Source = new Uri("avares://CreationEditor.Avalonia/Resources/Style/ItemsControlStyles.axaml"),
                },
            },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var deleteButtons = editor.GetVisualDescendants()
            .OfType<Button>()
            .Where(b => ReferenceEquals(b.Command, editor.RemoveRowsCommand))
            .ToList();

        Assert.Single(deleteButtons);

        deleteButtons[0].Command?.Execute(deleteButtons[0].CommandParameter);
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(editor.Rows);
        Assert.Empty(editable.Keywords);
    }
}
