using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Services.Strings;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Strings;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Skyrim.Avalonia.Models.Record.Editor.Subrecord;

[IReactiveObject]
public sealed partial class EditableRank : IRecordEditSource {
    public event Action<IRecordEdit>? EditRecorded;

    private readonly bool _isInitializing;

    /// <summary>
    /// Backing store of the gendered titles, so all languages are preserved across copies.
    /// </summary>
    public GenderedItem<TranslatedString?> Title { get; } = new(null, null);

    [GenerateJournalingProperty] public partial string? Insignia { get; set; }

    /// <summary>
    /// The male title in the current global string language.
    /// </summary>
    public string? MaleTitle {
        get => Title.Male?.GetCurrentLanguageStringOrDefault();
        set => SetTitleString(true, value);
    }

    /// <summary>
    /// The female title in the current global string language.
    /// </summary>
    public string? FemaleTitle {
        get => Title.Female?.GetCurrentLanguageStringOrDefault();
        set => SetTitleString(false, value);
    }

    public EditableRank() {}

    public EditableRank(IRankGetter source) {
        _isInitializing = true;
        Insignia = source.Insignia;
        Title.Male = source.Title?.Male?.DeepCopy();
        Title.Female = source.Title?.Female?.DeepCopy();
        _isInitializing = false;
    }

    private void SetTitleString(bool isMale, string? value) {
        var language = StringLanguage.Current;
        var current = isMale ? Title.Male : Title.Female;
        var oldValue = current is not null && current.TryLookup(language, out var existing) ? existing : null;
        if (Equals(oldValue, value)) return;

        ApplyTitleString(isMale, language, value);
        if (!_isInitializing) {
            EditRecorded?.Invoke(new FieldRecordEdit<string?>(
                (isMale ? "MaleTitle" : "FemaleTitle") + ":" + language,
                oldValue,
                value,
                v => ApplyTitleString(isMale, language, v)));
        }
        this.RaisePropertyChanged(isMale ? nameof(MaleTitle) : nameof(FemaleTitle));
    }

    private void ApplyTitleString(bool isMale, Language language, string? value) {
        var current = isMale ? Title.Male : Title.Female;
        if (current is null) {
            current = new TranslatedString(language);
            if (isMale) {
                Title.Male = current;
            } else {
                Title.Female = current;
            }
        }
        current.Set(language, value);
        this.RaisePropertyChanged(isMale ? nameof(MaleTitle) : nameof(FemaleTitle));
    }

    private void OnEditablePropertyChanged<T>(string fieldId, T oldValue, T newValue, Action<T> apply) {
        if (Equals(oldValue, newValue)) return;

        if (!_isInitializing) {
            EditRecorded?.Invoke(new FieldRecordEdit<T>(fieldId, oldValue, newValue, apply));
        }
        this.RaisePropertyChanged(fieldId);
    }

    public Rank ToRank(uint number) {
        var hasTitle = Title.Male?.NumLanguages > 0 || Title.Female?.NumLanguages > 0;
        return new Rank {
            Number = number,
            Insignia = Insignia,
            Title = hasTitle ? Title : null,
        };
    }
}
