using Mutagen.Bethesda.Plugins.Records;
namespace CreationEditor;

public static class GenderedItemExtension {
    extension<T>(IGenderedItemGetter<T> genderedItem) {
        public string GetName(Func<T, string?> stringSelector) {
            var maleString = stringSelector(genderedItem.Male);
            var femaleString = stringSelector(genderedItem.Female);

            if (maleString.IsNullOrWhiteSpace()) {
                if (femaleString.IsNullOrWhiteSpace()) {
                    return string.Empty;
                }

                return femaleString;
            }

            if (femaleString.IsNullOrWhiteSpace()) return maleString;

            return string.Equals(maleString, femaleString)
                ? maleString
                : $"{maleString} / {femaleString}";
        }
    }
}
