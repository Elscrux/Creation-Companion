using BuildStripper.Models.FeatureFlag;
using CreationEditor;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Avalonia.ViewModels.Mod;
using CreationEditor.Services.Environment;
using DynamicData.Binding;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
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
    [Reactive] public partial string Name { get; set; }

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
    public IObservableCollection<ReactiveWorldspaceRegions> AllowedRegions { get; }
    public ILinkCacheProvider LinkCacheProvider { get; }
    public Func<ReactiveWorldspaceRegions> ReactiveWorldspaceRegionsFactory { get; }

    public FeatureFlagEditorVM(
        FeatureFlag featureFlag,
        Func<SingleModPickerVMOptions, SingleModPickerVM> modPickerVMFactory,
        ILinkCacheProvider linkCacheProvider) {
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
                .DistinctBy(r => r.FormKey)
                .ToList());
    }
}
