using CreationEditor;
using CreationEditor.Services.Mutagen.Record;
using Mutagen.Bethesda.Skyrim;
namespace SearchPlugin.Models;

public sealed class LoadScreen(IRecordController recordController) : TextSearcher<ISkyrimMod, ISkyrimModGetter, ILoadScreen, ILoadScreenGetter>(recordController) {
    public override string SearcherName => "LoadScreen";

    protected override IEnumerable<string?> GetText(ILoadScreenGetter record) {
        yield return record.Description.GetCurrentLanguageStringOrDefault();
    }
    protected override void ReplaceText(ILoadScreen record, string oldText, string newText, StringComparison comparison) {
        if (oldText.Equals(record.Description.GetCurrentLanguageStringOrDefault(), comparison)) {
            record.Description = record.Description.SetCurrentLanguage(newText);
        }
    }
}
