using CreationEditor.Services.Asset;
using CreationEditor.Services.DataSource;
using CreationEditor.Services.Environment;
using CreationEditor.Services.Mutagen.FormLink;
using CreationEditor.Services.Mutagen.References.Cache;
using CreationEditor.Services.Mutagen.References.Parser;
using CreationEditor.Services.Mutagen.References.Query;
using CreationEditor.Services.Mutagen.Type;
using CreationEditor.Services.Notification;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Assets;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Assets;
using Mutagen.Bethesda.Plugins.Records;
using Noggog;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;
using ScriptFileParser = CreationEditor.Services.Mutagen.References.Parser.ScriptFileParser;
namespace CreationEditor.Services.Mutagen.References;

[IReactiveObject]
public sealed partial class ReferenceService : IReferenceService {
    private readonly MultipleDisposable _multipleDisposable = new();
    private readonly IEditorEnvironment _editorEnvironment;
    private readonly IMutagenCommonAspectsProvider _mutagenCommonAspectsProvider;

    // Asset reference controllers
    private readonly ReferenceController<IModGetter, RecordModPair, AssetReferenceCache<IFormLinkIdentifier>, IAssetLinkGetter, IFormLinkIdentifier, IReferencedAsset>
        _recordAssetReferenceController;
    private readonly ReferenceController<IDataSource, DataSourceFileLink, AssetReferenceCache<DataRelativePath>, IAssetLinkGetter, DataRelativePath, IReferencedAsset>
        _nifTextureReferenceController;
    private readonly ReferenceController<IDataSource, DataSourceFileLink, AssetReferenceCache<DataRelativePath>, IAssetLinkGetter, DataRelativePath, IReferencedAsset>
        _nifBehaviorReferenceController;
    private readonly ReferenceController<IDataSource, DataSourceFileLink, AssetReferenceCache<DataRelativePath>, IAssetLinkGetter, DataRelativePath, IReferencedAsset>
        _scriptAssetReferenceController;
    private readonly ReferenceController<IDataSource, DataSourceFileLink, AssetReferenceCache<DataRelativePath>, IAssetLinkGetter, DataRelativePath, IReferencedAsset>
        _behaviorAnimationReferenceController;

    // Record reference controllers
    private readonly ReferenceController<IModGetter, RecordModPair, RecordReferenceCache, IFormLinkIdentifier, IFormLinkIdentifier, IReferencedRecord>
        _recordReferenceController;
    private readonly ReferenceController<IModGetter, RecordModPair, DictionaryReferenceCache<string, IFormLinkIdentifier>, string, IFormLinkIdentifier, IReferencedRecord>
        _recordGlobalVariableReferenceController;
    private readonly ReferenceController<IDataSource, DataSourceFileLink, AssetDictionaryReferenceCache<string>, string, DataRelativePath, IReferencedRecord>
        _nifSoundReferenceController;
    private readonly ReferenceController<IDataSource, DataSourceFileLink, AssetDictionaryReferenceCache<uint>, uint, DataRelativePath, IReferencedRecord>
        _nifAddonNodeReferenceController;
    private readonly ReferenceController<IDataSource, DataSourceFileLink, AssetDictionaryReferenceCache<string>, string, DataRelativePath, IReferencedRecord>
        _behaviorSoundReferenceController;
    private readonly ReferenceController<IDataSource, DataSourceFileLink, AssetDictionaryReferenceCache<string>, string, DataRelativePath, IReferencedRecord>
        _behaviorAnimObjectReferenceController;

    private readonly ReferenceSubscriptionManager<IFormLinkIdentifier, IFormLinkIdentifier, IReferencedRecord> _recordReferenceSubscriptionManager;
    private readonly ReferenceSubscriptionManager<string, IFormLinkIdentifier, IReferencedRecord> _recordGlobalVariableReferenceSubscriptionManager;
    private readonly ReferenceSubscriptionManager<string, DataRelativePath, IReferencedRecord> _assetRecordReferenceSubscriptionManager;
    private readonly ReferenceSubscriptionManager<uint, DataRelativePath, IReferencedRecord> _nifAddonNodeReferenceSubscriptionManager;
    private readonly ReferenceSubscriptionManager<IAssetLinkGetter, IFormLinkIdentifier, IReferencedAsset> _recordAssetReferenceSubscriptionManager;
    private readonly ReferenceSubscriptionManager<IAssetLinkGetter, DataRelativePath, IReferencedAsset> _assetReferenceSubscriptionManager;

    [ObservableAsProperty] public partial bool IsLoadingCurrently { get; }
    [ObservableAsProperty] public partial bool IsLoadingAssetReferencesCurrently { get; }
    [ObservableAsProperty] public partial bool IsLoadingRecordReferencesCurrently { get; }
    public IObservable<bool> IsLoading { get; }
    public IObservable<bool> IsLoadingAssetReferences { get; }
    public IObservable<bool> IsLoadingRecordReferences { get; }

    public ReferenceService(
        IEditorEnvironment editorEnvironment,
        IDataSourceService dataSourceService,
        INotificationService notificationService,
        IMutagenCommonAspectsProvider mutagenCommonAspectsProvider,
        // Update Triggers
        Func<ModReferenceUpdateTrigger<DictionaryReferenceCache<string, IFormLinkIdentifier>, string, IReferencedRecord>> stringModReferenceUpdateTrigger,
        Func<ModReferenceUpdateTrigger<RecordReferenceCache, IFormLinkIdentifier, IReferencedRecord>> modReferenceUpdateTrigger,
        Func<ModReferenceUpdateTrigger<AssetReferenceCache<IFormLinkIdentifier>, IAssetLinkGetter, IReferencedAsset>> modAssetReferenceUpdateTrigger,
        Func<DataSourceReferenceUpdateTrigger<AssetReferenceCache<DataRelativePath>, IAssetLinkGetter, IReferencedAsset>> dataSourceReferenceUpdateTrigger,
        Func<DataSourceReferenceUpdateTrigger<AssetDictionaryReferenceCache<uint>, uint, IReferencedRecord>> addonNodeReferenceUpdateTrigger,
        Func<DataSourceReferenceUpdateTrigger<AssetDictionaryReferenceCache<string>, string, IReferencedRecord>> editorIdStringRecordReferenceUpdateTrigger,
        // Cache Controllers
        RecordReferenceCacheController recordReferenceCacheController,
        AssetReferenceCacheController<IModGetter, IFormLinkIdentifier> recordAssetReferenceCacheController,
        AssetReferenceCacheController<IDataSource, DataRelativePath> assetAssetReferenceCacheController,
        DictionaryReferenceCacheController<IModGetter, string, IFormLinkIdentifier> stringModDictionaryReferenceCacheController,
        AssetDictionaryReferenceCacheController<string> stringAssetDictionaryReferenceCacheController,
        AssetDictionaryReferenceCacheController<uint> intAssetDictionaryReferenceCacheController,
        // Query Configs
        RecordReferenceQueryConfig recordReferenceQueryConfig,
        RecordGlobalVariableReferenceQueryConfig recordGlobalVariableReferenceQueryConfig,
        RecordAssetReferenceQueryConfig recordAssetReferenceQueryConfig,
        DictionaryAssetReferenceQueryConfig<NifAddonNodeLinkParser, AssetDictionaryReferenceCache<uint>, uint> nifAddonNodeReferenceQueryConfig,
        DictionaryAssetReferenceQueryConfig<NifSoundLinkParser, AssetDictionaryReferenceCache<string>, string> nifSoundReferenceQueryConfig,
        DictionaryAssetReferenceQueryConfig<BehaviorSoundLinkParser, AssetDictionaryReferenceCache<string>, string> behaviorSoundReferenceQueryConfig,
        DictionaryAssetReferenceQueryConfig<BehaviorAnimObjectLinkParser, AssetDictionaryReferenceCache<string>, string> behaviorAnimObjectReferenceQueryConfig,
        AssetReferenceCacheQueryConfig<NifTextureParser> nifTextureReferenceQueryConfig,
        AssetReferenceCacheQueryConfig<NifBehaviorParser> nifBehaviorParserReferenceQueryConfig,
        AssetReferenceCacheQueryConfig<BehaviorAnimationLinkParser> behaviorAnimationReferenceQueryConfig,
        AssetReferenceCacheQueryConfig<ScriptFileParser> scriptAssetReferenceQueryConfig) {
        _editorEnvironment = editorEnvironment;
        _mutagenCommonAspectsProvider = mutagenCommonAspectsProvider;

        _recordReferenceSubscriptionManager =
            new ReferenceSubscriptionManager<IFormLinkIdentifier, IFormLinkIdentifier, IReferencedRecord>(
                record => editorEnvironment.LinkCache.ResolveMod(record.Record.FormKey.ModKey) is null,
                (record, change) => record.RecordReferences.Apply(change, FormLinkIdentifierEqualityComparer.Instance),
                (record, newData) => record.RecordReferences.AddRange(newData),
                asset => asset.Record);

        _recordGlobalVariableReferenceSubscriptionManager =
            new ReferenceSubscriptionManager<string, IFormLinkIdentifier, IReferencedRecord>(
                record => editorEnvironment.LinkCache.ResolveMod(record.Record.FormKey.ModKey) is null,
                (record, change) => record.RecordReferences.Apply(change, FormLinkIdentifierEqualityComparer.Instance),
                (record, newData) => record.RecordReferences.AddRange(newData),
                record => record.Record.EditorID);

        _assetRecordReferenceSubscriptionManager = new ReferenceSubscriptionManager<string, DataRelativePath, IReferencedRecord>(
            record => editorEnvironment.LinkCache.ResolveMod(record.Record.FormKey.ModKey) is null,
            (record, change) => record.AssetReferences.Apply(change),
            (record, newData) => record.AssetReferences.AddRange(newData),
            record => record.Record.EditorID);

        _nifAddonNodeReferenceSubscriptionManager = new ReferenceSubscriptionManager<uint, DataRelativePath, IReferencedRecord>(
            record => editorEnvironment.LinkCache.ResolveMod(record.Record.FormKey.ModKey) is null,
            (record, change) => record.AssetReferences.Apply(change),
            (record, newData) => record.AssetReferences.AddRange(newData),
            record => mutagenCommonAspectsProvider.GetAddonNodeIndex(record.Record) ?? 0,
            record => mutagenCommonAspectsProvider.GetAddonNodeIndex(record.Record) is not null);

        _recordAssetReferenceSubscriptionManager = new ReferenceSubscriptionManager<IAssetLinkGetter, IFormLinkIdentifier, IReferencedAsset>(
            asset => !dataSourceService.FileExistsOrAlias(asset.AssetLink.DataRelativePath).HasValue,
            (asset, change) => asset.RecordReferences.Apply(change),
            (record, newData) => record.RecordReferences.AddRange(newData),
            asset => asset.AssetLink,
            comparer: AssetLinkEqualityComparer.Instance);

        _assetReferenceSubscriptionManager = new ReferenceSubscriptionManager<IAssetLinkGetter, DataRelativePath, IReferencedAsset>(
            asset => !dataSourceService.FileExistsOrAlias(asset.AssetLink.DataRelativePath).HasValue,
            (asset, change) => asset.AssetReferences.Apply(change),
            (record, newData) => record.AssetReferences.AddRange(newData),
            asset => asset.AssetLink,
            comparer: AssetLinkEqualityComparer.Instance);

        // TODO add direct asset references from scripts, see https://ck.uesp.net/wiki/PlayTerrainEffect_-_ObjectReference

        _recordReferenceController =
            new ReferenceController<IModGetter, RecordModPair, RecordReferenceCache, IFormLinkIdentifier, IFormLinkIdentifier, IReferencedRecord>(
                notificationService,
                modReferenceUpdateTrigger(),
                recordReferenceCacheController,
                recordReferenceQueryConfig,
                _recordReferenceSubscriptionManager);

        _recordGlobalVariableReferenceController =
            new ReferenceController<IModGetter, RecordModPair, DictionaryReferenceCache<string, IFormLinkIdentifier>, string, IFormLinkIdentifier, IReferencedRecord>(
                notificationService,
                stringModReferenceUpdateTrigger(),
                stringModDictionaryReferenceCacheController,
                recordGlobalVariableReferenceQueryConfig,
                _recordGlobalVariableReferenceSubscriptionManager);

        _recordAssetReferenceController =
            new ReferenceController<IModGetter, RecordModPair, AssetReferenceCache<IFormLinkIdentifier>, IAssetLinkGetter, IFormLinkIdentifier,
                IReferencedAsset>(
                notificationService,
                modAssetReferenceUpdateTrigger(),
                recordAssetReferenceCacheController,
                recordAssetReferenceQueryConfig,
                _recordAssetReferenceSubscriptionManager);

        _nifAddonNodeReferenceController =
            new ReferenceController<IDataSource, DataSourceFileLink, AssetDictionaryReferenceCache<uint>, uint, DataRelativePath, IReferencedRecord>(
                notificationService,
                addonNodeReferenceUpdateTrigger(),
                intAssetDictionaryReferenceCacheController,
                nifAddonNodeReferenceQueryConfig,
                _nifAddonNodeReferenceSubscriptionManager);

        _nifTextureReferenceController =
            new ReferenceController<IDataSource, DataSourceFileLink, AssetReferenceCache<DataRelativePath>, IAssetLinkGetter, DataRelativePath,
                IReferencedAsset>(
                notificationService,
                dataSourceReferenceUpdateTrigger(),
                assetAssetReferenceCacheController,
                nifTextureReferenceQueryConfig,
                _assetReferenceSubscriptionManager);

        _nifSoundReferenceController =
            new ReferenceController<IDataSource, DataSourceFileLink, AssetDictionaryReferenceCache<string>, string, DataRelativePath, IReferencedRecord>(
                notificationService,
                editorIdStringRecordReferenceUpdateTrigger(),
                stringAssetDictionaryReferenceCacheController,
                nifSoundReferenceQueryConfig,
                _assetRecordReferenceSubscriptionManager);

        _nifBehaviorReferenceController =
            new ReferenceController<IDataSource, DataSourceFileLink, AssetReferenceCache<DataRelativePath>, IAssetLinkGetter, DataRelativePath,
                IReferencedAsset>(
                notificationService,
                dataSourceReferenceUpdateTrigger(),
                assetAssetReferenceCacheController,
                nifBehaviorParserReferenceQueryConfig,
                _assetReferenceSubscriptionManager);

        _behaviorSoundReferenceController =
            new ReferenceController<IDataSource, DataSourceFileLink, AssetDictionaryReferenceCache<string>, string, DataRelativePath, IReferencedRecord>(
                notificationService,
                editorIdStringRecordReferenceUpdateTrigger(),
                stringAssetDictionaryReferenceCacheController,
                behaviorSoundReferenceQueryConfig,
                _assetRecordReferenceSubscriptionManager);

        _behaviorAnimObjectReferenceController =
            new ReferenceController<IDataSource, DataSourceFileLink, AssetDictionaryReferenceCache<string>, string, DataRelativePath, IReferencedRecord>(
                notificationService,
                editorIdStringRecordReferenceUpdateTrigger(),
                stringAssetDictionaryReferenceCacheController,
                behaviorAnimObjectReferenceQueryConfig,
                _assetRecordReferenceSubscriptionManager);

        _behaviorAnimationReferenceController =
            new ReferenceController<IDataSource, DataSourceFileLink, AssetReferenceCache<DataRelativePath>, IAssetLinkGetter, DataRelativePath,
                IReferencedAsset>(
                notificationService,
                dataSourceReferenceUpdateTrigger(),
                assetAssetReferenceCacheController,
                behaviorAnimationReferenceQueryConfig,
                _assetReferenceSubscriptionManager);

        _scriptAssetReferenceController =
            new ReferenceController<IDataSource, DataSourceFileLink, AssetReferenceCache<DataRelativePath>, IAssetLinkGetter, DataRelativePath,
                IReferencedAsset>(
                notificationService,
                dataSourceReferenceUpdateTrigger(),
                assetAssetReferenceCacheController,
                scriptAssetReferenceQueryConfig,
                _assetReferenceSubscriptionManager);

        IsLoadingAssetReferences = _recordAssetReferenceController.IsLoading
            .CombineLatest(_nifTextureReferenceController.IsLoading,
                _nifBehaviorReferenceController.IsLoading,
                _scriptAssetReferenceController.IsLoading,
                _behaviorAnimationReferenceController.IsLoading,
                (a, b, c, e, f) => a || b || c || e || f)
            .Replay(1)
            .RefCount();

        IsLoadingRecordReferences = _recordReferenceController.IsLoading
            .CombineLatest(_recordGlobalVariableReferenceController.IsLoading,
                _nifSoundReferenceController.IsLoading,
                _behaviorSoundReferenceController.IsLoading,
                _behaviorAnimObjectReferenceController.IsLoading,
                _nifAddonNodeReferenceController.IsLoading,
                (a, b, c, d, e, f) => a || b || c || d || e || f)
            .Replay(1)
            .RefCount();

        IsLoading = IsLoadingAssetReferences.CombineLatest(IsLoadingRecordReferences, (a, b) => a || b)
            .Replay(1)
            .RefCount();

        _isLoadingCurrentlyHelper = IsLoading
            .ToProperty(this, x => x.IsLoadingCurrently)
            .DisposeWith(_multipleDisposable);

        _isLoadingAssetReferencesCurrentlyHelper = IsLoadingAssetReferences
            .ToProperty(this, x => x.IsLoadingAssetReferencesCurrently)
            .DisposeWith(_multipleDisposable);

        _isLoadingRecordReferencesCurrentlyHelper = IsLoadingRecordReferences
            .ToProperty(this, x => x.IsLoadingRecordReferencesCurrently)
            .DisposeWith(_multipleDisposable);
    }

    public IDisposable GetReferencedAsset(IAssetLinkGetter asset, out IReferencedAsset referencedAsset) {
        var recordAssetReferences = _recordAssetReferenceController.GetReferences(asset);
        var nifTextureReferences = _nifTextureReferenceController.GetReferences(asset);
        var nifBehaviorReferences = _nifBehaviorReferenceController.GetReferences(asset);
        var scriptReferences = _scriptAssetReferenceController.GetReferences(asset);
        var behaviorReferences = _behaviorAnimationReferenceController.GetReferences(asset);
        referencedAsset = new ReferencedAsset(asset,
            recordAssetReferences,
            nifTextureReferences
                .Concat(scriptReferences)
                .Concat(nifBehaviorReferences)
                .Concat(behaviorReferences));

        var recordDisposable = _recordAssetReferenceSubscriptionManager.Register(referencedAsset);
        var assetDisposable = _assetReferenceSubscriptionManager.Register(referencedAsset);

        var disposables = new[] { recordDisposable, assetDisposable }.WhereNotNull().ToArray();
        return new MultipleDisposable(disposables);
    }

    public IDisposable GetReferencedRecord<TMajorRecordGetter>(
        TMajorRecordGetter record,
        out IReferencedRecord<TMajorRecordGetter> outReferencedRecord)
        where TMajorRecordGetter : IMajorRecordGetter {
        var recordReferences = _recordReferenceController.GetReferences(record);
        var editorId = record.EditorID;
        if (editorId is not null) {
            recordReferences = recordReferences.Concat(_recordGlobalVariableReferenceController.GetReferences(editorId));
        }

        IEnumerable<DataRelativePath> assetReferences;
        if (editorId is not null) {
            assetReferences = _nifSoundReferenceController.GetReferences(editorId)
                .Concat(_behaviorSoundReferenceController.GetReferences(editorId))
                .Concat(_behaviorAnimObjectReferenceController.GetReferences(editorId));
        } else {
            assetReferences = [];
        }

        var addonNodeIndex = _mutagenCommonAspectsProvider.GetAddonNodeIndex(record);
        if (addonNodeIndex is not null) {
            assetReferences = assetReferences.Concat(_nifAddonNodeReferenceController.GetReferences(addonNodeIndex.Value));
        }

        outReferencedRecord = new ReferencedRecord<TMajorRecordGetter>(record, recordReferences, assetReferences);

        var nifAddonNodeDisposable = _nifAddonNodeReferenceSubscriptionManager.Register(outReferencedRecord);
        var assetRecordDisposable = _assetRecordReferenceSubscriptionManager.Register(outReferencedRecord);
        var recordDisposable = _recordReferenceSubscriptionManager.Register(outReferencedRecord);
        var globalVariableDisposable = _recordGlobalVariableReferenceSubscriptionManager.Register(outReferencedRecord);

        var disposables = new[] { nifAddonNodeDisposable, assetRecordDisposable, recordDisposable, globalVariableDisposable }.WhereNotNull().ToArray();
        return new MultipleDisposable(disposables);
    }

    public IEnumerable<IFormLinkIdentifier> GetRecordReferences(IFormLinkIdentifier formLink) {
        var references = _recordReferenceController.GetReferences(formLink);

        if (formLink.Type.InheritsFrom(_mutagenCommonAspectsProvider.GlobalVariableType)
         && _editorEnvironment.LinkCache.TryResolveIdentifier(formLink.FormKey, _mutagenCommonAspectsProvider.GlobalVariableType, out var identifier)
         && identifier is not null) {
            references = references.Concat(_recordGlobalVariableReferenceController.GetReferences(identifier));
        }

        return references;
    }

    public IEnumerable<IFormLinkIdentifier> GetRecordReferences(IAssetLinkGetter assetLink) =>
        _recordAssetReferenceController.GetReferences(assetLink);

    public IEnumerable<DataRelativePath> GetAssetReferences(IFormLinkIdentifier formLink) {
        if (formLink.Type.InheritsFrom(_mutagenCommonAspectsProvider.AddonNodeRecordType)
         && _editorEnvironment.LinkCache.TryResolve(formLink, out var addonNode)) {
            // Record is an addon node
            var addonNodeIndex = _mutagenCommonAspectsProvider.GetAddonNodeIndex(addonNode);
            if (addonNodeIndex is not null) {
                return _nifAddonNodeReferenceController.GetReferences(addonNodeIndex.Value);
            }
        } else if (formLink.Type.InheritsFrom(_mutagenCommonAspectsProvider.SoundDescriptorRecordType)
         && _editorEnvironment.LinkCache.TryResolve(formLink, out var soundDescriptor)
         && soundDescriptor is { EditorID: {} soundDescriptorEditorId }) {
            // Record is a sound
            return _nifSoundReferenceController.GetReferences(soundDescriptorEditorId)
                .Concat(_behaviorAnimObjectReferenceController.GetReferences(soundDescriptorEditorId));
        } else if (formLink.Type.InheritsFrom(_mutagenCommonAspectsProvider.SoundMarkerRecordType)
         && _editorEnvironment.LinkCache.TryResolve(formLink, out var soundMarker)
         && soundMarker is { EditorID: {} soundMarkerEditorId }) {
            // Record is a sound
            return _nifSoundReferenceController.GetReferences(soundMarkerEditorId)
                .Concat(_behaviorAnimObjectReferenceController.GetReferences(soundMarkerEditorId));
        } else if (formLink.Type.InheritsFrom(_mutagenCommonAspectsProvider.AnimObjectRecordType)
         && _editorEnvironment.LinkCache.TryResolve(formLink, out var animObject)
         && animObject is { EditorID: {} animObjectEditorId }) {
            // Record is an anim object
            return _behaviorSoundReferenceController.GetReferences(animObjectEditorId);
        }

        return [];
    }

    public IEnumerable<DataRelativePath> GetAssetReferences(IAssetLinkGetter assetLink) {
        var nifTextureReferences = _nifTextureReferenceController.GetReferences(assetLink);
        var nifBehaviorReferences = _nifBehaviorReferenceController.GetReferences(assetLink);
        var scriptReferences = _scriptAssetReferenceController.GetReferences(assetLink);
        var behaviorReferences = _behaviorAnimationReferenceController.GetReferences(assetLink);

        return nifTextureReferences
            .Concat(scriptReferences)
            .Concat(nifBehaviorReferences)
            .Concat(behaviorReferences);
    }

    public IEnumerable<string> GetMissingRecordLinks(DataSourceFileLink fileFileLink) {
        var addonNodeIndices = _nifAddonNodeReferenceController.GetLinks(fileFileLink).ToHashSet();

        if (addonNodeIndices.Count > 0) {
            foreach (var addonNode in
                _editorEnvironment.LinkCache.PriorityOrder.WinningOverrides(_mutagenCommonAspectsProvider.AddonNodeRecordType)) {
                var addonNodeIndex = _mutagenCommonAspectsProvider.GetAddonNodeIndex(addonNode);
                if (addonNodeIndex is null) continue;

                addonNodeIndices.Remove(addonNodeIndex.Value);
            }

            foreach (var addonNodeIndex in addonNodeIndices) {
                yield return "Addon Node: " + addonNodeIndex;
            }
        }

        var soundEditorIds = _nifSoundReferenceController.GetLinks(fileFileLink)
            .Concat(_behaviorSoundReferenceController.GetLinks(fileFileLink))
            .ToArray();
        if (soundEditorIds.Length > 0) {
            foreach (var soundEditorId in soundEditorIds) {
                if (_editorEnvironment.LinkCache.TryResolve(soundEditorId, _mutagenCommonAspectsProvider.SoundDescriptorRecordType, out _)) continue;
                if (_editorEnvironment.LinkCache.TryResolve(soundEditorId, _mutagenCommonAspectsProvider.SoundMarkerRecordType, out _)) continue;

                yield return "Sound: " + soundEditorId;
            }
        }

        var animObjectEditorIds = _behaviorAnimObjectReferenceController.GetLinks(fileFileLink).ToArray();
        if (animObjectEditorIds.Length > 0) {
            foreach (var animObjectEditorId in animObjectEditorIds) {
                if (_editorEnvironment.LinkCache.TryResolve(animObjectEditorId, _mutagenCommonAspectsProvider.AnimObjectRecordType, out _)) continue;

                yield return "Anim Object: " + animObjectEditorId;
            }
        }
    }

    public IEnumerable<IAssetLinkGetter> GetAssetLinks(DataSourceFileLink fileFileLink) =>
        _nifTextureReferenceController.GetLinks(fileFileLink)
            .Concat(_nifBehaviorReferenceController.GetLinks(fileFileLink))
            .Concat(_behaviorAnimationReferenceController.GetLinks(fileFileLink))
            .Concat(_scriptAssetReferenceController.GetLinks(fileFileLink));

    public IEnumerable<IAssetLinkGetter> GetAssetLinks(IMajorRecordGetter record, IModGetter? mod = null) {
        mod ??= _editorEnvironment.LinkCache.GetMod(record.FormKey.ModKey);
        return _recordAssetReferenceController.GetLinks((record, mod));
    }

    public IEnumerable<IFormLinkIdentifier> GetRecordLinks(DataSourceFileLink fileFileLink) {
        IEnumerable<IMajorRecordGetter> recordLinks = [];

        var soundEditorIDs = _nifSoundReferenceController
            .GetLinks(fileFileLink)
            .Concat(_behaviorSoundReferenceController.GetLinks(fileFileLink))
            .ToHashSet();
        if (soundEditorIDs.Count > 0) {
            var soundRecords = _editorEnvironment.LinkCache.PriorityOrder.WinningOverrides(_mutagenCommonAspectsProvider.SoundDescriptorRecordType)
                .Select(sound => {
                    if (sound.EditorID is null) return null;

                    if (soundEditorIDs.Contains(sound.EditorID)) {
                        return sound;
                    }

                    return null;
                })
                .WhereNotNull();

            recordLinks = recordLinks.Concat(soundRecords);
        }

        var animObjectEditorIds = _behaviorAnimObjectReferenceController
            .GetLinks(fileFileLink)
            .ToHashSet();
        if (animObjectEditorIds.Count > 0) {
            var animObjectRecords = _editorEnvironment.LinkCache.PriorityOrder.WinningOverrides(_mutagenCommonAspectsProvider.AnimObjectRecordType)
                .Select(animObject => {
                    if (animObject.EditorID is null) return null;

                    if (animObjectEditorIds.Contains(animObject.EditorID)) {
                        return animObject;
                    }

                    return null;
                })
                .WhereNotNull();

            recordLinks = recordLinks.Concat(animObjectRecords);
        }

        var addonNodeIndices = _nifAddonNodeReferenceController
            .GetLinks(fileFileLink)
            .ToHashSet();
        if (addonNodeIndices.Count > 0) {
            var addonNodes = _editorEnvironment.LinkCache.PriorityOrder.WinningOverrides(_mutagenCommonAspectsProvider.AddonNodeRecordType)
                .Select(addonNode => {
                    var nodeIndex = _mutagenCommonAspectsProvider.GetAddonNodeIndex(addonNode);
                    if (nodeIndex is null) return null;

                    if (addonNodeIndices.Contains(nodeIndex.Value)) {
                        return addonNode;
                    }

                    return null;
                })
                .WhereNotNull();

            recordLinks = recordLinks.Concat(addonNodes);
        }

        return recordLinks;
    }

    public IEnumerable<IFormLinkIdentifier> GetRecordLinks(IMajorRecordGetter record, IModGetter? mod = null) {
        mod ??= _editorEnvironment.LinkCache.GetMod(record.FormKey.ModKey);

        var referencedGlobals = _recordGlobalVariableReferenceController.GetLinks((record, mod))
            .Select(editorId => _editorEnvironment.LinkCache.TryResolve(editorId, _mutagenCommonAspectsProvider.GlobalVariableType, out var global) ? global : null)
            .WhereNotNull();

        return _recordReferenceController.GetLinks((record, mod))
            .Concat(referencedGlobals);
    }

    public int GetReferenceCount(IAssetLink assetLink) => GetRecordReferences(assetLink).Count() + GetAssetReferences(assetLink).Count();

    public int GetReferenceCount(IFormLinkIdentifier formLink) => GetRecordReferences(formLink).Count() + GetAssetReferences(formLink).Count();
}
