using Mutagen.Bethesda.Plugins.Aspects;
using Mutagen.Bethesda.Plugins.Records;
namespace CreationEditor;

public static class MajorRecordQueryableGetterExtension {
    extension(IMajorRecordQueryableGetter recordQueryable) {
        public string? GetHumanReadableName() {
            return recordQueryable switch {
                ITranslatedNamedGetter { Name: {} translatedName } => translatedName.GetCurrentLanguageStringOrDefault(),
                INamedGetter { Name: {} name } => name,
                IMajorRecordGetter { EditorID: {} editorID } => editorID,
                IFormKeyGetter formKeyGetter => formKeyGetter.FormKey.ToString(),
                _ => recordQueryable.ToString(),
            };
        }
    }

    extension(INamedRequiredGetter named) {
        /// <summary>
        /// The display name of the record in the current global string language, falling back to the
        /// default language string.
        /// </summary>
        public string? GetCurrentLanguageName() {
            return named switch {
                ITranslatedNamedGetter { Name: {} translatedName } => translatedName.GetCurrentLanguageStringOrDefault(),
                INamedGetter { Name: {} name } => name,
                _ => null,
            };
        }
    }
}
