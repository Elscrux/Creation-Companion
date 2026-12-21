using CreationEditor;
using CreationEditor.Services.Mutagen.Record;
using Mutagen.Bethesda.Skyrim;
namespace SearchPlugin.Models;

public sealed class Activator(IRecordController recordController) : TextSearcher<ISkyrimMod, ISkyrimModGetter, IActivator, IActivatorGetter>(recordController) {
    public override string SearcherName => "Activator";

    protected override IEnumerable<string?> GetText(IActivatorGetter record) {
        yield return record.ActivateTextOverride?.GetCurrentLanguageStringOrDefault();
    }

    protected override void ReplaceText(IActivator record, string oldText, string newText, StringComparison comparison) {
        if (record.ActivateTextOverride is null) return;
        if (!oldText.Equals(record.ActivateTextOverride.GetCurrentLanguageStringOrDefault(), comparison)) return;

        record.ActivateTextOverride = record.ActivateTextOverride.SetCurrentLanguage(newText);
    }
}
