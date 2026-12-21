using CreationEditor.Avalonia.Models.Settings.Strings;
using Mutagen.Bethesda.Strings;
namespace CreationEditor.Avalonia.Services.Strings;

public interface IStringLanguageProvider {
    /// <summary>
    /// The language translated strings are currently viewed and edited in.
    /// </summary>
    Language Language { get; }

    /// <summary>
    /// Emits the new language whenever the global string language changed.
    /// </summary>
    IObservable<Language> LanguageChanged { get; }

    /// <summary>
    /// Emitted right before the language switches, so editor owned mirrors can commit their
    /// current content into the still active language.
    /// </summary>
    IObservable<Language> BeforeLanguageChanged { get; }

    /// <summary>
    /// Languages available in the current game, supplied by the game layer.
    /// </summary>
    IReadOnlyList<Language> AvailableLanguages { get; }

    StringLanguageSetting Setting { get; }

    /// <summary>
    /// Switches the global string language. Values currently shown are committed into the previous
    /// language first, then all fields refresh with the new language or the English fallback.
    /// </summary>
    void Set(Language language);
}
