using CreationEditor;
using CreationEditor.Services.Mutagen.Record;
using Mutagen.Bethesda.Skyrim;
namespace SearchPlugin.Models;

public sealed class Book(IRecordController recordController) : TextSearcher<ISkyrimMod, ISkyrimModGetter, IBook, IBookGetter>(recordController) {
    public override string SearcherName => "Book";

    protected override IEnumerable<string?> GetText(IBookGetter record) {
        if (record.Description is not null) yield return record.Description.GetCurrentLanguageStringOrDefault();

        yield return record.BookText.GetCurrentLanguageStringOrDefault();
    }

    protected override void ReplaceText(IBook record, string oldText, string newText, StringComparison comparison) {
        if (record.Description is not null && oldText.Equals(record.Description.GetCurrentLanguageStringOrDefault(), comparison)) {
            record.Description = record.Description.SetCurrentLanguage(newText);
        }

        if (oldText.Equals(record.BookText.GetCurrentLanguageStringOrDefault(), comparison)) {
            record.BookText = record.BookText.SetCurrentLanguage(newText);
        }
    }
}
