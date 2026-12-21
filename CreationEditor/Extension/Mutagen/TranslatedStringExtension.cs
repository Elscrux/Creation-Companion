using CreationEditor.Services.Strings;
using Mutagen.Bethesda.Strings;
namespace CreationEditor;

public static class TranslatedStringExtension {
    extension(TranslatedString translatedString) {
        public string? GetLanguageStringOrDefault(Language language) => translatedString.TryLookup(language, out var languageString)
            ? languageString
            : translatedString.String;

        /// <summary>
        /// The string of the current global string language, falling back to the target language string.
        /// </summary>
        public string? GetCurrentLanguageStringOrDefault() => translatedString.GetLanguageStringOrDefault(StringLanguage.Current);
    }

    extension(ITranslatedStringGetter translatedString) {
        /// <summary>
        /// The string of the current global string language, falling back to the target language string.
        /// </summary>
        public string? GetCurrentLanguageStringOrDefault() => translatedString.TryLookup(StringLanguage.Current, out var languageString)
            ? languageString
            : translatedString.String;
    }

    extension(TranslatedString? translatedString) {
        /// <summary>
        /// Sets the given text for the current global string language, preserving the strings of the
        /// other languages. Creates the translated string if it does not exist yet.
        /// </summary>
        public TranslatedString SetCurrentLanguage(string newText) {
            if (translatedString is null) return new TranslatedString(StringLanguage.Current, newText);

            translatedString.Set(StringLanguage.Current, newText);
            return translatedString;
        }
    }
}
