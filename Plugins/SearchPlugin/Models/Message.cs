using CreationEditor;
using CreationEditor.Services.Mutagen.Record;
using Mutagen.Bethesda.Skyrim;
namespace SearchPlugin.Models;

public sealed class Message(IRecordController recordController) : TextSearcher<ISkyrimMod, ISkyrimModGetter, IMessage, IMessageGetter>(recordController) {
    public override string SearcherName => "Message";

    protected override IEnumerable<string?> GetText(IMessageGetter record) {
        yield return record.Description.GetCurrentLanguageStringOrDefault();
    }

    protected override void ReplaceText(IMessage record, string oldText, string newText, StringComparison comparison) {
        if (oldText.Equals(record.Description.GetCurrentLanguageStringOrDefault(), comparison)) {
            record.Description = record.Description.SetCurrentLanguage(newText);
        }
    }
}
