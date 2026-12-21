using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Avalonia.Models.Settings.Strings;
using CreationEditor.Avalonia.Services.Record.Editor;
using CreationEditor.Avalonia.Services.Strings;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Services.Environment;
using CreationEditor.Services.Settings;
using CreationEditor.Services.Strings;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Strings;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using Xunit;
namespace CreationEditor.Skyrim.Avalonia.Tests.Models.Record.Editor;

public sealed partial class TestMirrorVM : ViewModel {
    private string? _bookText;
    private string? _description;

    public IRecordEditorSession<EditableBook, Book, IBookGetter> Session { get; }

    [GenerateStringMirror(nameof(Session))]
    public string? BookText {
        get => _bookText;
        set {
            if (_bookText == value) return;
            _bookText = value;
            this.RaisePropertyChanged(nameof(BookText));
        }
    }

    [GenerateStringMirror(nameof(Session))]
    public string? Description {
        get => _description;
        set {
            if (_description == value) return;
            _description = value;
            this.RaisePropertyChanged(nameof(Description));
        }
    }

    public TestMirrorVM(IRecordEditorSession<EditableBook, Book, IBookGetter> session, IStringLanguageProvider provider) {
        Session = session;
        InitializeStringMirrors(provider);
    }
}

public sealed class StringMirrorGeneratorTests {
    private sealed class StubSession(Book record, EditableBook editableRecord, IEditJournal journal)
        : ViewModel, IRecordEditorSession<EditableBook, Book, IBookGetter> {
        public Book Record { get; } = record;
        IMajorRecord IRecordEditorSession.Record => Record;
        public EditableBook EditableRecord { get; } = editableRecord;
        public IEditJournal Journal { get; } = journal;
        public ReactiveCommand<RxVoid, RxVoid> SaveCommand { get; } = ReactiveCommand.Create(() => { });
        public ReactiveCommand<RxVoid, RxVoid> UndoCommand { get; } = ReactiveCommand.Create(() => { });
        public ReactiveCommand<RxVoid, RxVoid> RedoCommand { get; } = ReactiveCommand.Create(() => { });
        public ILinkCacheProvider LinkCacheProvider => null!;
        public IEnumerable<RecordEditorAction> DefaultActions => [];
        public IObservable<bool> IsDirty => new Signal<bool>();
        public IObservable<bool> IsRecordDeleted => new Signal<bool>();
        public IObservable<IBookGetter> LocalRecordChanged => new Signal<IBookGetter>();
        IObservable<IMajorRecordGetter> IRecordEditorSession.LocalRecordChanged => new Signal<IMajorRecordGetter>();
        public Book GetLocalRecord() => Record;
        IMajorRecordGetter IRecordEditorSession.GetLocalRecord() => Record;
    }

    private sealed class StubSettingImporter<TSetting> : ISettingImporter<TSetting> where TSetting : class, ISettingModel {
        public TSetting? Import(ISetting setting) => null;
    }

    public StringMirrorGeneratorTests() {
        StringLanguage.Set(Language.English);
    }

    private sealed record TestContext(
        EditableBook Editable,
        EditJournal Journal,
        List<string> FieldIds,
        StubSession Session,
        StringLanguageProvider Provider,
        TestMirrorVM VM);

    private static StringLanguageProvider CreateProvider() => new(
        [Language.English, Language.German, Language.French],
        new StubSettingImporter<StringLanguageSetting>());

    private static TestContext CreateContext() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var book = new Book(mod) {
            EditorID = "TestBook",
            BookText = new TranslatedString(Language.English, "Original"),
            Description = new TranslatedString(Language.English, "A description"),
        };
        var editable = new EditableBook(book);
        var journal = new EditJournal();
        journal.Attach(editable);
        var fieldIds = new List<string>();
        editable.EditRecorded += edit => fieldIds.Add(edit.FieldId ?? "");

        var session = new StubSession(book, editable, journal);
        var provider = CreateProvider();
        var vm = new TestMirrorVM(session, provider);
        return new TestContext(editable, journal, fieldIds, session, provider, vm);
    }

    [Fact]
    public void InitialSync_ReadsCurrentLanguageValues() {
        var context = CreateContext();

        Assert.Equal("Original", context.VM.BookText);
        Assert.Equal("A description", context.VM.Description);
        Assert.Empty(context.FieldIds);
        Assert.False(context.Journal.CanUndo);
    }

    [Fact]
    public void UserEdit_WritesThroughAndJournals() {
        var context = CreateContext();

        context.VM.BookText = "Changed";

        Assert.Equal(["BookText:English"], context.FieldIds);
        Assert.Equal("Changed", context.Editable.GetBookTextString(Language.English));
        Assert.True(context.Journal.CanUndo);

        context.Journal.Undo();
        Assert.Equal("Original", context.VM.BookText);
        Assert.Equal("Original", context.Editable.GetBookTextString(Language.English));

        context.Journal.Redo();
        Assert.Equal("Changed", context.VM.BookText);
    }

    [Fact]
    public void LanguageSwitch_CommitsAndFallsBackWithoutPhantomEdits() {
        var context = CreateContext();

        context.VM.BookText = "Changed";
        context.FieldIds.Clear();

        // Switching to a language without its own string shows the English fallback
        context.Provider.Set(Language.German);
        Assert.Equal("Changed", context.VM.BookText);
        Assert.Empty(context.FieldIds);

        // Editing in German writes and journals the German string
        context.VM.BookText = "Deutscher Text";
        Assert.Equal(["BookText:German"], context.FieldIds);
        Assert.Equal("Deutscher Text", context.Editable.GetBookTextString(Language.German));
        context.FieldIds.Clear();

        // Switching to a missing language falls back without writing the fallback into it
        context.Provider.Set(Language.French);
        Assert.Equal("Changed", context.VM.BookText);
        Assert.Empty(context.FieldIds);
        Assert.False(context.Editable.BookText.TryLookup(Language.French, out _));

        // Switching back restores each language value
        context.Provider.Set(Language.German);
        Assert.Equal("Deutscher Text", context.VM.BookText);
        context.Provider.Set(Language.English);
        Assert.Equal("Changed", context.VM.BookText);
    }

    [Fact]
    public void Undo_RefreshesMirrorForActiveLanguage() {
        var context = CreateContext();

        context.Provider.Set(Language.German);
        context.VM.BookText = "Deutscher Text";
        Assert.Equal("Deutscher Text", context.VM.BookText);

        context.Journal.Undo();
        Assert.Equal("Original", context.VM.BookText);
        Assert.True(context.Journal.CanRedo);
    }

    [Fact]
    public void EmptyDescription_CanBeClearedAndUndone() {
        var context = CreateContext();

        Assert.Equal("A description", context.VM.Description);

        context.VM.Description = null;
        Assert.Equal(["Description:English"], context.FieldIds);
        Assert.False(context.Editable.Description?.TryLookup(Language.English, out _) ?? false);

        context.Journal.Undo();
        Assert.Equal("A description", context.VM.Description);
    }
}
