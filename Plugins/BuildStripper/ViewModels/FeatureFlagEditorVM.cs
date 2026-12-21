using BuildStripper.Models.FeatureFlag;
using CreationEditor;
using CreationEditor.Avalonia.Constants;
using CreationEditor.Avalonia.Services.Avalonia;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Avalonia.ViewModels.Mod;
using CreationEditor.Services.Environment;
using CreationEditor.Services.Mutagen.Type;
using CreationEditor.Services.Opal;
using DynamicData.Binding;
using Mutagen.Bethesda.Environments.DI;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
using Serilog;
namespace BuildStripper.ViewModels;

[IReactiveObject]
public sealed partial class ReactiveFormKey {
    [Reactive] public partial FormKey FormKey { get; set; }
}

[IReactiveObject]
public sealed partial class ReactiveWorldspaceRegions {
    public ReactiveWorldspaceRegions(ILinkCacheProvider linkCacheProvider) {
        Filter = (formKey, _) => {
            if (!linkCacheProvider.LinkCache.TryResolve<IRegionGetter>(formKey, out var region)) return false;

            return region.Worldspace.FormKey == Worldspace;
        };
    }

    [Reactive] public partial FormKey Worldspace { get; set; }
    [Reactive] public partial int CellRangeToKeepOutsidePlayableArea { get; set; } = 2;
    public IObservableCollection<ReactiveFormKey> Regions { get; init; } = new ObservableCollectionExtended<ReactiveFormKey>();
    public Func<FormKey, string?, bool> Filter { get; }
}

public sealed partial class FeatureFlagEditorVM : ViewModel {
    private readonly IOplFileReader _oplFileReader;
    private readonly IFilePickerService _filePickerService;
    private readonly IMutagenTypeProvider _mutagenTypeProvider;
    private readonly IGameReleaseContext _gameReleaseContext;
    private readonly ILogger _logger;

    [Reactive] public partial string Name { get; set; }
    [Reactive] public partial string? OplImportWarning { get; set; }

    public ModKey ModKey { get; }
    public SingleModPickerVM ModPickerVM { get; }
    public IObservableCollection<IQuestGetter> EssentialQuests { get; }
    public IObservableCollection<IQuestGetter> UnusedQuests { get; }
    public IObservableCollection<IKeywordGetter> EssentialKeywords { get; }
    public IObservableCollection<IKeywordGetter> UnusedKeywords { get; }
    public IObservableCollection<ICellGetter> EssentialInteriorCells { get; }
    public IObservableCollection<ICellGetter> UnusedInteriorCells { get; }
    public IObservableCollection<ILoadScreenGetter> EssentialLoadScreens { get; }
    public IObservableCollection<ILoadScreenGetter> UnusedLoadScreens { get; }
    public IObservableCollection<IIdleAnimationGetter> EssentialIdleAnimations { get; }
    public IObservableCollection<IIdleAnimationGetter> UnusedIdleAnimations { get; }
    public IObservableCollection<ReactiveFormKey> AdditionalEssentialRecords { get; }
    public IObservableCollection<ReactiveWorldspaceRegions> AllowedRegions { get; }
    public ILinkCacheProvider LinkCacheProvider { get; }
    public Func<ReactiveWorldspaceRegions> ReactiveWorldspaceRegionsFactory { get; }

    public FeatureFlagEditorVM(
        FeatureFlag featureFlag,
        Func<SingleModPickerVMOptions, SingleModPickerVM> modPickerVMFactory,
        ILinkCacheProvider linkCacheProvider,
        IOplFileReader oplFileReader,
        IFilePickerService filePickerService,
        IMutagenTypeProvider mutagenTypeProvider,
        IGameReleaseContext gameReleaseContext,
        ILogger logger) {
        _oplFileReader = oplFileReader;
        _filePickerService = filePickerService;
        _mutagenTypeProvider = mutagenTypeProvider;
        _gameReleaseContext = gameReleaseContext;
        _logger = logger;
        LinkCacheProvider = linkCacheProvider;
        Name = featureFlag.Name;
        ModKey = featureFlag.ModKey;
        ModPickerVM = modPickerVMFactory(new SingleModPickerVMOptions {
            DefaultValueFilter = mod => mod.ModKey == featureFlag.ModKey,
        });

        var mod = LinkCacheProvider.LinkCache.ResolveMod(ModPickerVM.SelectedMod?.ModKey);

        ReactiveWorldspaceRegionsFactory = () => new ReactiveWorldspaceRegions(LinkCacheProvider);

        EssentialQuests = GetEssentialRecords<IQuestGetter>();
        UnusedQuests = GetUnusedRecords(EssentialQuests, mod);

        EssentialKeywords = GetEssentialRecords<IKeywordGetter>();
        UnusedKeywords = GetUnusedRecords(EssentialKeywords, mod);

        EssentialInteriorCells = GetEssentialRecords<ICellGetter>();
        UnusedInteriorCells = GetUnusedRecords(EssentialInteriorCells, mod);

        EssentialLoadScreens = GetEssentialRecords<ILoadScreenGetter>();
        UnusedLoadScreens = GetUnusedRecords(EssentialLoadScreens, mod);

        EssentialIdleAnimations = GetEssentialRecords<IIdleAnimationGetter>();
        UnusedIdleAnimations = GetUnusedRecords(EssentialIdleAnimations, mod);

        var typedEssentialFormKeys = EssentialQuests.Select(x => x.FormKey)
            .Concat(EssentialKeywords.Select(x => x.FormKey))
            .Concat(EssentialInteriorCells.Select(x => x.FormKey))
            .Concat(EssentialLoadScreens.Select(x => x.FormKey))
            .Concat(EssentialIdleAnimations.Select(x => x.FormKey))
            .ToHashSet();
        AdditionalEssentialRecords = new ObservableCollectionExtended<ReactiveFormKey>(
            featureFlag.EssentialRecords
                .Select(link => link.FormKey)
                .Where(formKey => !formKey.IsNull && !typedEssentialFormKeys.Contains(formKey))
                .Distinct()
                .Select(formKey => new ReactiveFormKey { FormKey = formKey }));

        AllowedRegions = new ObservableCollectionExtended<ReactiveWorldspaceRegions>(
            featureFlag.AllowedRegions.Select(wr => new ReactiveWorldspaceRegions(LinkCacheProvider) {
                Worldspace = wr.Worldspace.FormKey,
                CellRangeToKeepOutsidePlayableArea = wr.CellViewDistanceRangeToKeepOutsidePlayableArea,
                Regions = new ObservableCollectionExtended<ReactiveFormKey>(
                    wr.Regions.Select(r => new ReactiveFormKey { FormKey = r.FormKey })),
            })
        );

        this.WhenAnyValue(x => x.ModPickerVM.SelectedMod)
            .SubscribePrimitives(UpdateUnusedRecords)
            .DisposeWith(Disposables);

        ObservableCollectionExtended<T> GetEssentialRecords<T>()
            where T : class, IMajorRecordQueryableGetter => new(
            featureFlag.EssentialRecords
                .DistinctBy(x => x.FormKey)
                .Select(link => LinkCacheProvider.LinkCache.TryResolve<T>(link.FormKey, out var r) ? r : null)
                .WhereNotNull());
    }

    private void UpdateUnusedRecords(IModKeyed? selectedMod) {
        if (selectedMod is { ModKey: var modKey }) {
            var newMod = LinkCacheProvider.LinkCache.ResolveMod(modKey);
            UnusedQuests.ReplaceWith(GetUnusedRecords(EssentialQuests, newMod));
            UnusedKeywords.ReplaceWith(GetUnusedRecords(EssentialKeywords, newMod));
            UnusedInteriorCells.ReplaceWith(GetUnusedRecords(EssentialInteriorCells, newMod));
            UnusedLoadScreens.ReplaceWith(GetUnusedRecords(EssentialLoadScreens, newMod));
            UnusedIdleAnimations.ReplaceWith(GetUnusedRecords(EssentialIdleAnimations, newMod));
        } else {
            UnusedQuests.ReplaceWith([]);
            UnusedKeywords.ReplaceWith([]);
            UnusedInteriorCells.ReplaceWith([]);
            UnusedLoadScreens.ReplaceWith([]);
            UnusedIdleAnimations.ReplaceWith([]);
        }
    }

    private static IObservableCollection<T> GetUnusedRecords<T>(IObservableCollection<T> essentialRecords, IModGetter? currentMod)
        where T : class, IMajorRecordGetter {
        if (currentMod is null) return new ObservableCollectionExtended<T>();

        return new ObservableCollectionExtended<T>(currentMod.EnumerateMajorRecords<T>()
            .Where(q => !essentialRecords.Contains(q))
            .Where(q => q.EditorID is not null)
            .OrderBy(q => q.EditorID, StringComparer.OrdinalIgnoreCase)
        );
    }

    [ReactiveCommand]
    private async Task ImportOplFiles() {
        var filePaths = await _filePickerService.PickFilesAsync("Select OPAL files", StandardFileTypes.Opl);
        if (filePaths.Count == 0) return;

        OplImportWarning = null;
        var unresolvedEditorIds = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var failedFiles = new List<string>();
        var addedCount = 0;
        var recordTypes = _mutagenTypeProvider.GetRecordGetterTypes(_gameReleaseContext.Release).ToArray();
        var existingFormKeys = EssentialQuests.Select(x => x.FormKey)
            .Concat(EssentialKeywords.Select(x => x.FormKey))
            .Concat(EssentialInteriorCells.Select(x => x.FormKey))
            .Concat(EssentialLoadScreens.Select(x => x.FormKey))
            .Concat(EssentialIdleAnimations.Select(x => x.FormKey))
            .Concat(AdditionalEssentialRecords.Select(x => x.FormKey))
            .Where(formKey => !formKey.IsNull)
            .ToHashSet();

        foreach (var filePath in filePaths) {
            OplFile oplFile;
            try {
                oplFile = _oplFileReader.Read(filePath);
            } catch (Exception e) {
                _logger.Here().Error(e, "Failed to read OPAL file {FilePath}", filePath);
                failedFiles.Add(Path.GetFileName(filePath));
                continue;
            }

            foreach (var entry in oplFile.Entries) {
                FormKey formKey;
                try {
                    if (!LinkCacheProvider.LinkCache.TryResolveIdentifier(entry.EditorId, recordTypes, out formKey) || formKey.IsNull) {
                        unresolvedEditorIds.Add(entry.EditorId);
                        continue;
                    }
                } catch (Exception e) {
                    _logger.Here().Debug(e, "Failed to resolve OPAL EditorID {EditorId}", entry.EditorId);
                    unresolvedEditorIds.Add(entry.EditorId);
                    continue;
                }

                if (!existingFormKeys.Add(formKey)) continue;

                AdditionalEssentialRecords.Add(new ReactiveFormKey { FormKey = formKey });
                addedCount++;
            }
        }

        var warnings = new List<string>();
        if (failedFiles.Count > 0) {
            warnings.Add($"Failed to read {failedFiles.Count} OPAL file(s): {string.Join(", ", failedFiles)}");
        }
        if (unresolvedEditorIds.Count > 0) {
            var unresolvedPreview = string.Join(", ", unresolvedEditorIds.Take(10));
            if (unresolvedEditorIds.Count > 10) unresolvedPreview += ", ...";
            warnings.Add($"Could not resolve {unresolvedEditorIds.Count} OPAL EditorID(s): {unresolvedPreview}");
        }
        if (warnings.Count > 0) {
            OplImportWarning = string.Join(Environment.NewLine, warnings);
            _logger.Here().Warning("OPAL import finished with warnings: {Warnings}", OplImportWarning);
        }

        _logger.Here().Information("Imported OPAL records from {FileCount} file(s), {AddedCount} record(s) added, {UnresolvedCount} unresolved EditorID(s)",
            filePaths.Count,
            addedCount,
            unresolvedEditorIds.Count);
    }

    public FeatureFlag GetFeatureFlag() {
        return new FeatureFlag(
            Name,
            ModPickerVM.SelectedMod?.ModKey ?? ModKey,
            AllowedRegions.Select(wr => new WorldspaceRegions(
                new FormLinkGetter<IWorldspaceGetter>(wr.Worldspace),
                wr.Regions.Select(IFormLinkGetter<IRegionGetter> (r) => new FormLink<IRegionGetter>(r.FormKey)).ToList(),
                wr.CellRangeToKeepOutsidePlayableArea
            )).ToList(),
            EssentialQuests
                .Select(FormLinkInformation (r) => new FormLinkInformation(r.FormKey, typeof(ISkyrimMajorRecordGetter)))
                .Concat(EssentialKeywords
                    .Select(FormLinkInformation (r) => new FormLinkInformation(r.FormKey, typeof(ISkyrimMajorRecordGetter))))
                .Concat(EssentialInteriorCells
                    .Select(FormLinkInformation (r) => new FormLinkInformation(r.FormKey, typeof(ISkyrimMajorRecordGetter))))
                .Concat(EssentialLoadScreens
                    .Select(FormLinkInformation (r) => new FormLinkInformation(r.FormKey, typeof(ISkyrimMajorRecordGetter))))
                .Concat(EssentialIdleAnimations
                    .Select(FormLinkInformation (r) => new FormLinkInformation(r.FormKey, typeof(ISkyrimMajorRecordGetter))))
                .Concat(AdditionalEssentialRecords
                    .Select(x => x.FormKey)
                    .Where(formKey => !formKey.IsNull)
                    .Select(FormLinkInformation (formKey) => new FormLinkInformation(formKey, typeof(ISkyrimMajorRecordGetter))))
                .DistinctBy(r => r.FormKey)
                .ToList());
    }
}
