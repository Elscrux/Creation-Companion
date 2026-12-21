using CreationEditor;
using CreationEditor.Services.Mutagen.Record;
using Mutagen.Bethesda.Skyrim;
namespace SearchPlugin.Models;

public sealed class Topic(IRecordController recordController) : TextSearcher<ISkyrimMod, ISkyrimModGetter, IDialogTopic, IDialogTopicGetter>(recordController) {
    public override string SearcherName => "Dialogue";

    protected override IEnumerable<string?> GetText(IDialogTopicGetter record) {
        yield return record.Name?.GetCurrentLanguageStringOrDefault();

        foreach (var dialog in record.Responses) {
            yield return dialog.Prompt?.GetCurrentLanguageStringOrDefault();

            foreach (var response in dialog.Responses) {
                yield return response.Text.GetCurrentLanguageStringOrDefault();
            }
        }
    }

    protected override void ReplaceText(IDialogTopic record, string oldText, string newText, StringComparison comparison) {
        if (oldText.Equals(record.Name?.GetCurrentLanguageStringOrDefault(), comparison)) record.Name = record.Name.SetCurrentLanguage(newText);

        foreach (var resp in record.Responses) {
            if (oldText.Equals(resp.Prompt?.GetCurrentLanguageStringOrDefault(), comparison)) resp.Prompt = resp.Prompt.SetCurrentLanguage(newText);

            foreach (var response in resp.Responses.Where(response => oldText.Equals(response.Text.GetCurrentLanguageStringOrDefault(), comparison))) {
                response.Text = response.Text.SetCurrentLanguage(newText);
            }
        }
    }
}
