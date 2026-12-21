using CreationEditor;
using CreationEditor.Services.Mutagen.Record;
using Mutagen.Bethesda.Skyrim;
namespace SearchPlugin.Models;

public sealed class Quest(IRecordController recordController) : TextSearcher<ISkyrimMod, ISkyrimModGetter, IQuest, IQuestGetter>(recordController) {
    public override string SearcherName => "Quest";

    protected override IEnumerable<string?> GetText(IQuestGetter record) {
        yield return record.Name?.GetCurrentLanguageStringOrDefault();
        yield return record.Description?.GetCurrentLanguageStringOrDefault();

        foreach (var objective in record.Objectives) {
            yield return objective.DisplayText?.GetCurrentLanguageStringOrDefault();
        }

        foreach (var stage in record.Stages) {
            foreach (var log in stage.LogEntries) {
                yield return log.Entry?.GetCurrentLanguageStringOrDefault();
            }
        }
    }

    protected override void ReplaceText(IQuest record, string oldText, string newText, StringComparison comparison) {
        if (oldText.Equals(record.Name?.GetCurrentLanguageStringOrDefault(), comparison)) {
            record.Name = record.Name.SetCurrentLanguage(newText);
        }
        if (oldText.Equals(record.Description?.GetCurrentLanguageStringOrDefault(), comparison)) {
            record.Description = record.Description.SetCurrentLanguage(newText);
        }

        foreach (var objective in record.Objectives.Where(objective => oldText.Equals(objective.DisplayText?.GetCurrentLanguageStringOrDefault(), comparison))) {
            objective.DisplayText = objective.DisplayText.SetCurrentLanguage(newText);
        }

        var questLogEntries = record.Stages
            .SelectMany(x => x.LogEntries)
            .Where(logEntry => oldText.Equals(logEntry.Entry?.GetCurrentLanguageStringOrDefault(), comparison));

        foreach (var questLogEntry in questLogEntries) {
            questLogEntry.Entry = questLogEntry.Entry.SetCurrentLanguage(newText);
        }
    }
}
