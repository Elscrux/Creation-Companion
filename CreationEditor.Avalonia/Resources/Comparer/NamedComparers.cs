using CreationEditor.Resources.Comparer;
using Mutagen.Bethesda.Plugins.Aspects;
namespace CreationEditor.Avalonia.Comparer;

public static class NamedComparers {
    public static readonly FuncComparer<INamedRequiredGetter> NamedRequiredComparer
        = new((x, y) => {
            var xName = x.GetCurrentLanguageName();
            var yName = y.GetCurrentLanguageName();

            var xIsNullOrEmpty = xName.IsNullOrEmpty();
            var yIsNullOrEmpty = yName.IsNullOrEmpty();
            if (xIsNullOrEmpty) {
                if (yIsNullOrEmpty) return 0;

                return 1;
            }
            if (yIsNullOrEmpty) return -1;

            return StringComparer.OrdinalIgnoreCase.Compare(xName, yName);
        });
}
