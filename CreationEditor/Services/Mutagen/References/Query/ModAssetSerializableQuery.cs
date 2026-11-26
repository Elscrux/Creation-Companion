using CreationEditor.Services.Environment;
using CreationEditor.Services.Mutagen.References.Cache;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Assets;
using Mutagen.Bethesda.Plugins.Records;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using Serilog;
namespace CreationEditor.Services.Mutagen.References.Query;

public sealed class ModAssetSerializableQuery
    : IReferenceQuery<IModGetter, AssetReferenceCache<IFormLinkIdentifier>, IAssetLinkGetter, IFormLinkIdentifier>, IDisposable {
    private readonly MultipleDisposable _disposableDropoff = new();
    private readonly ILogger _logger;
    private IAssetLinkCache _assetLinkCache;

    public string Name => "Mod Asset Links";

    public ModAssetSerializableQuery(
        ILogger logger,
        ILinkCacheProvider linkCacheProvider) {
        _logger = logger;
        _assetLinkCache = linkCacheProvider.LinkCache.CreateImmutableAssetLinkCache();

        linkCacheProvider.LinkCacheChanged
            .SubscribePrimitives(linkCache => {
                _assetLinkCache.Dispose();
                _assetLinkCache = linkCache.CreateImmutableAssetLinkCache();
            })
            .DisposeWith(_disposableDropoff);
    }

    public string GetSourceName(IModGetter source) => source.ModKey.FileName;

    public void FillCache(IModGetter source, AssetReferenceCache<IFormLinkIdentifier> cache) {
        foreach (var record in source.EnumerateMajorRecords()) {
            try {
                var recordLink = record.ToLinkFromRuntimeType();
                foreach (var assetLinkGetter in record.EnumerateAllAssetLinks(_assetLinkCache, iterateNestedRecords: false).Where(l => !l.IsNull)) {
                    cache.Add(assetLinkGetter, recordLink);
                }
            } catch (Exception e) {
                _logger.Here().Error(e, "Error parsing asset references of {Record}", record);
            }
        }
    }

    public void FillCache(IFormLinkIdentifier reference, AssetReferenceCache<IFormLinkIdentifier> cache) {}

    public IEnumerable<IAssetLinkGetter> ParseRecord(IMajorRecordGetter record) {
        return record.EnumerateAllAssetLinks(_assetLinkCache)
            .Where(l => !l.IsNull);
    }

    public void Dispose() {
        _disposableDropoff.Dispose();
        _assetLinkCache.Dispose();
    }
}
