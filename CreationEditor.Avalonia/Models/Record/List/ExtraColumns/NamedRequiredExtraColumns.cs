using Avalonia.Controls;
using CreationEditor.Avalonia.Comparer;
using Mutagen.Bethesda.Plugins.Aspects;
namespace CreationEditor.Avalonia.Models.Record.List.ExtraColumns;

public sealed class NamedRequiredExtraColumns : ExtraColumns<INamedGetter> {
    public override IEnumerable<ExtraColumn> CreateColumns() {
        yield return new ExtraColumn(
            new DataGridTemplateColumn {
                Header = "Name",
                CellTemplate = IUntypedExtraColumns.GetTextCellTemplate(record => (record as INamedGetter)?.GetCurrentLanguageName()),
                CanUserSort = true,
                CustomSortComparer = ReferencedRecordComparers.NamedRequiredComparer,
                Width = new DataGridLength(100),
            },
            175);
    }
}
