using CreationEditor.Services.Asset;
using CreationEditor.Services.DataSource;
using Mutagen.Bethesda.Skyrim;
using Noggog;
namespace CreationEditor.Skyrim;

public static class ObjectBoundsExtensions {
    extension(IModelService modelService) {
        public ObjectBounds GetObjectBounds(DataSourceFileLink fileLink) {
            var bounds = modelService.GetBounds(fileLink);
            if (!bounds.HasValue) return new ObjectBounds();

            return new ObjectBounds {
                First = new P3Int16(
                    ToShort(bounds.Value.Min.X),
                    ToShort(bounds.Value.Min.Y),
                    ToShort(bounds.Value.Min.Z)),
                Second = new P3Int16(
                    ToShort(bounds.Value.Max.X),
                    ToShort(bounds.Value.Max.Y),
                    ToShort(bounds.Value.Max.Z)),
            };
        }
    }

    private static short ToShort(float value) => (short) Math.Clamp((int) MathF.Truncate(value), short.MinValue, short.MaxValue);
}
