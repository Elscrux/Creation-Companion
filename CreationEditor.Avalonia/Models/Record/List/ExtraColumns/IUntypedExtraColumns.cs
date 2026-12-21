using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using CreationEditor.Services.Mutagen.References;
using CreationEditor.Services.Strings;
using Mutagen.Bethesda.Plugins.Records;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.Models.Record.List.ExtraColumns;

public interface IUntypedExtraColumns {
    static FuncDataTemplate<IReferencedRecord> GetTextCellTemplate(Func<IMajorRecordGetter, object?> selector) {
        return new FuncDataTemplate<IReferencedRecord>((record, _) => new TextBlock {
            Name = "CellTextBlock",
            [!TextBlock.TextProperty] = record.WhenAnyValue(x => x.Record)
                .CombineLatest(StringLanguage.Changed.StartWith(StringLanguage.Current), (r, _) => selector(r)?.ToString())
                .ToBinding(),
        });
    }

    static FuncDataTemplate<IReferencedRecord> GetTextCellTemplate(Func<IReferencedRecord, BindingBase> bindingSelector) {
        return new FuncDataTemplate<IReferencedRecord>((record, _) => new TextBlock {
            Name = "CellTextBlock",
            [!TextBlock.TextProperty] = bindingSelector(record),
        });
    }

    IEnumerable<ExtraColumn> CreateColumns();
}
