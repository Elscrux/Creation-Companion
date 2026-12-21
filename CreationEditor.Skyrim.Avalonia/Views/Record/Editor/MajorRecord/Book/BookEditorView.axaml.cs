using Avalonia.Controls;
using Avalonia.Interactivity;
using AvaloniaEdit.Document;
using AvaloniaEdit.TextMate;
using CreationEditor.Avalonia.ViewModels.Record.Editor;
using CreationEditor.Skyrim.Avalonia.ViewModels.Record.Editor.MajorRecord.Book;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI;
using ReactiveUI.Avalonia;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using TextMateSharp.Grammars;
namespace CreationEditor.Skyrim.Avalonia.Views.Record.Editor.MajorRecord.Book;

public partial class BookEditorView : ReactiveUserControl<BookEditorVM> {
    private readonly Signal<string> _textChanged = new();

    public BookEditorView() {
        InitializeComponent();

        SetupEditor();

        this.WhenActivated(disposable => {
            this.WhenAnyValue(view => view.DataContext)
                .KeepNotNull()
                .OfType<BookEditorVM>()
                .SubscribePrimitives(vm => {
                    TextEditor.Document = new TextDocument(vm.BookText ?? string.Empty);
                    vm.BookText = TextEditor.Document.Text;

                    vm.StringLanguageProvider.LanguageChanged
                        .StartWith(vm.Language)
                        .SubscribePrimitives(language => {
                            TextEditor.Document.Text = vm.Session.EditableRecord.BookText.TryLookup(language, out var bookText)
                                ? bookText
                                : vm.Session.EditableRecord.BookText;
                        })
                        .DisposeWith(disposable);

                    _textChanged
                        .ThrottleShort()
                        .SubscribePrimitives(text => vm.BookText = text)
                        .DisposeWith(disposable);
                })
                .DisposeWith(disposable);
        });
    }

    public BookEditorView(IRecordEditorVM<Mutagen.Bethesda.Skyrim.Book, IBookGetter> vm) : this() => DataContext = vm;

    private void SetupEditor() {
        var registryOptions = new RegistryOptions(ThemeName.DarkPlus);
        var textMateInstallation = TextEditor.InstallTextMate(registryOptions);
        var scopeByLanguageId = registryOptions.GetScopeByLanguageId("markdown");
        textMateInstallation.SetGrammar(scopeByLanguageId);

        TextEditor.TextChanged += (_, _) => _textChanged.OnNext(TextEditor.Document.Text);
    }

    private void Switch_OnClick(object? sender, RoutedEventArgs e) {
        var previewRow = Preview.GetValue(Grid.RowProperty);
        var editorRow = TextEditor.GetValue(Grid.RowProperty);

        PreviewGrid.RowDefinitions[editorRow].MinHeight = 250;
        PreviewGrid.RowDefinitions[previewRow].MinHeight = 50;

        Preview[Grid.RowProperty] = editorRow;
        TextEditor[Grid.RowProperty] = previewRow;
    }
}
