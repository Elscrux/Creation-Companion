using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Avalonia.Services.Record.Editor;
using CreationEditor.Avalonia.Services.Strings;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Avalonia.ViewModels.Asset.Picker;
using CreationEditor.Avalonia.ViewModels.Record.Editor;
using CreationEditor.Services.Asset;
using CreationEditor.Services.DataSource;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;
using CreationEditor.Skyrim.Avalonia.Views.Record.Editor.MajorRecord.Book.Preview;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Skyrim.Assets;
using Mutagen.Bethesda.Strings;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Skyrim.Avalonia.ViewModels.Record.Editor.MajorRecord.Book;

public sealed partial class BookEditorVM : ViewModel, IRecordEditorVM<Mutagen.Bethesda.Skyrim.Book, IBookGetter> {
    private readonly Func<HtmlConverterOptions, HtmlConverter> _htmlConverterFactory;

    IRecordEditorSession IRecordEditorVM.Session => Session;
    public IRecordEditorSession<EditableBook, Mutagen.Bethesda.Skyrim.Book, IBookGetter> Session { get; }

    public AssetLinkPickerVM ModelPicker { get; }

    public IStringLanguageProvider StringLanguageProvider { get; }

    /// <summary>
    /// The language the book text is currently viewed and edited in. Writes through to the global
    /// string language, switching it for every open record editor.
    /// </summary>
    public Language Language {
        get => StringLanguageProvider.Language;
        set => StringLanguageProvider.Set(value);
    }

    [GenerateStringMirror(nameof(Session))]
    [Reactive] public partial string? BookText { get; set; }
    [GenerateStringMirror(nameof(Session))]
    [Reactive] public partial string? Description { get; set; }

    public RecordAnalyzerPanelVM AnalyzerPanel { get; }

    public IObservable<bool> IsNote { get; }

    public BookEditorVM(
        Mutagen.Bethesda.Skyrim.Book book,
        Func<Mutagen.Bethesda.Skyrim.Book, Func<IBookGetter, EditableBook>, Func<EditableBook, IBookGetter>,
            IRecordEditorSession<EditableBook, Mutagen.Bethesda.Skyrim.Book, IBookGetter>> sessionFactory,
        Func<HtmlConverterOptions, HtmlConverter> htmlConverterFactory,
        Func<IRecordEditorSession, RecordAnalyzerPanelVM> analyzerPanelFactory,
        Func<AssetLinkPickerVMOptions, AssetLinkPickerVM> assetLinkPickerFactory,
        IModelService modelService,
        IDataSourceService dataSourceService,
        IStringLanguageProvider stringLanguageProvider) {
        _htmlConverterFactory = htmlConverterFactory;
        StringLanguageProvider = stringLanguageProvider;

        StringLanguageProvider.LanguageChanged
            .SubscribePrimitives(_ => this.RaisePropertyChanged(nameof(Language)))
            .DisposeWith(Disposables);

        Session = sessionFactory(book, b => new EditableBook(b, modelService, dataSourceService), b => b.ToRecord()).DisposeWith(Disposables);
        AnalyzerPanel = analyzerPanelFactory(Session).DisposeWith(Disposables);
        ModelPicker = assetLinkPickerFactory(new AssetLinkPickerVMOptions {
            ScopedTypes = [typeof(SkyrimModelAssetType)],
        }).DisposeWith(Disposables);

        IsNote = Session.EditableRecord
            .WhenAnyValueUnsafe(x => x.InventoryArtFormKey)
            .Select(x => Session.LinkCacheProvider.LinkCache.TryResolveIdentifier<IStaticGetter>(x, out var editorId)
             && editorId is not null
             && editorId.Contains("note", StringComparison.OrdinalIgnoreCase));

        InitializeStringMirrors(StringLanguageProvider);
    }

    public HtmlConverter CreateHtmlConverter(HtmlConverterOptions options) => _htmlConverterFactory(options);
}
