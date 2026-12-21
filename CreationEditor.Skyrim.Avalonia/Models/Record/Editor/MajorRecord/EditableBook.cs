using CreationEditor.Avalonia.Models.Mod.Editor;
using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Services.Asset;
using CreationEditor.Services.DataSource;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
namespace CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;

public enum BookTeaches {
    Nothing,
    Skill,
    Spell,
}

[GenerateRecordEditor(typeof(Book))]
public sealed partial class EditableBook : Book, IEditableRecord<Book> {
    private readonly IModelService? _modelService;
    private readonly IDataSourceService? _dataSourceService;

    public static BookTeaches[] BookTeachesValues { get; } = Enum.GetValues<BookTeaches>();

    public EditableBook(IBookGetter source, IModelService? modelService, IDataSourceService? dataSourceService) : this(source) {
        _modelService = modelService;
        _dataSourceService = dataSourceService;
    }

    [GenerateJournalingProperty] public partial BookTeaches TeachesOption { get; set; }

    [GenerateJournalingProperty] public partial Skill? Skill { get; set; }

    public BookSkill BookSkill { get; } = new();
    public BookSpell BookSpell { get; } = new();

    public FormKey BookSpellFormKey {
        get => BookSpell.Spell.FormKey;
        set {
            var oldValue = BookSpell.Spell.FormKey;
            BookSpell.Spell.FormKey = value;
            OnEditablePropertyChanged(nameof(BookSpellFormKey), oldValue, value, v => BookSpell.Spell.FormKey = v);
        }
    }

    partial void AfterLoaded(IBookGetter source) {
        switch (source.Teaches) {
            case BookSkill bookSkill:
                TeachesOption = BookTeaches.Skill;
                Skill = bookSkill.Skill;
                break;
            case BookSpell bookSpell:
                TeachesOption = BookTeaches.Spell;
                BookSpell.Spell.FormKey = bookSpell.Spell.FormKey;
                break;
            case null:
            case BookTeachesNothing:
                TeachesOption = BookTeaches.Nothing;
                break;
            default:
                throw new InvalidOperationException();
        }
    }

    partial void OnCopyTo(Book record) {
        record.Teaches = TeachesOption switch {
            BookTeaches.Nothing => null,
            BookTeaches.Skill => new BookSkill { Skill = Skill },
            BookTeaches.Spell => BookSpell,
            _ => throw new InvalidOperationException(),
        };

        UpdateModelBounds(record);
    }

    /// <summary>
    /// Recalculates the object bounds from the selected model, so the saved record always carries
    /// bounds that match its model.
    /// </summary>
    private void UpdateModelBounds(Book record) {
        if (_modelService is null || _dataSourceService is null) return;

        var path = Model.File.DataRelativePath;
        var fileLink = _dataSourceService.GetFileLink(path);
        if (fileLink is null) return;

        record.ObjectBounds = _modelService.GetObjectBounds(fileLink);
    }
}
