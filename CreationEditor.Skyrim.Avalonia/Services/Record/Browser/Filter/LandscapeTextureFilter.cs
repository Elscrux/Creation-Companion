using CreationEditor.Avalonia.Models.Record.Browser;
using CreationEditor.Avalonia.Services.Record.Browser.Filter;
using CreationEditor.Services.Environment;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;
namespace CreationEditor.Skyrim.Avalonia.Services.Record.Browser.Filter;

public sealed class LandscapeTextureFilter(ILinkCacheProvider linkCacheProvider) : RecordFilter<ILandscapeTextureGetter> {
    public override IEnumerable<RecordFilterListing> GetListings(Type type) {
        var finishedFormKeys = new HashSet<FormKey>();

        return linkCacheProvider.LinkCache.PriorityOrder.WinningOverrides<ILandscapeTextureGetter>()
            .SelectWhere(landscapeTexture => {
                if (finishedFormKeys.Contains(landscapeTexture.MaterialType.FormKey)
                 || !landscapeTexture.MaterialType.TryResolve(linkCacheProvider.LinkCache, out var materialType)
                 || materialType.EditorID is null) {
                    return TryGet<RecordFilterListing>.Failure;
                }

                finishedFormKeys.Add(materialType.FormKey);

                return TryGet<RecordFilterListing>.Succeed(new RecordFilterListing(
                    materialType.EditorID,
                    record =>
                        record is ILandscapeTextureGetter l
                     && l.MaterialType.FormKey == materialType.FormKey));
            });
    }
}
