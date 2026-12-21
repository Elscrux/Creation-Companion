using CreationEditor.Avalonia.Services.Record.Editor;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Avalonia.ViewModels.Record.Editor;
using CreationEditor.Skyrim.Avalonia.Services.Record.Editor;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI.Primitives;
using EditableFaction = CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord.EditableFaction;
namespace CreationEditor.Skyrim.Avalonia.ViewModels.Record.Editor.MajorRecord.Faction;

public sealed class FactionEditorVM : ViewModel, IRecordEditorVM<Mutagen.Bethesda.Skyrim.Faction, IFactionGetter> {
    IRecordEditorSession IRecordEditorVM.Session => Core;
    public IRecordEditorSession<EditableFaction, Mutagen.Bethesda.Skyrim.Faction, IFactionGetter> Core { get; }

    public Func<IPlacedGetter, bool> ChestFilter { get; }
    public RelationEditorVM? RelationEditorVM { get; set; }
    public RankEditorVM? RankEditorVM { get; set; }
    public RecordAnalyzerPanelVM AnalyzerPanel { get; }

    public IConditionCopyPasteController ConditionsCopyPasteController { get; }

    public FactionEditorVM(
        Mutagen.Bethesda.Skyrim.Faction faction,
        Func<Mutagen.Bethesda.Skyrim.Faction, Func<IFactionGetter, EditableFaction>, Func<EditableFaction, IFactionGetter>,
            IRecordEditorSession<EditableFaction, Mutagen.Bethesda.Skyrim.Faction, IFactionGetter>> sessionFactory,
        IConditionCopyPasteController conditionsCopyPasteController,
        Func<IRecordEditorSession, RecordAnalyzerPanelVM> analyzerPanelFactory) {
        ConditionsCopyPasteController = conditionsCopyPasteController;

        Core = sessionFactory(faction, f => new EditableFaction(f), f => f.ToRecord()).DisposeWith(Disposables);
        AnalyzerPanel = analyzerPanelFactory(Core).DisposeWith(Disposables);

        RelationEditorVM?.Dispose();
        RelationEditorVM = new RelationEditorVM(this);
        RelationEditorVM.DisposeWith(Disposables);
        RankEditorVM?.Dispose();
        RankEditorVM = new RankEditorVM(this);
        RankEditorVM.DisposeWith(Disposables);

        ChestFilter = placed => {
            if (placed is not IPlacedObjectGetter placedObject) return false;

            var placeableObjectGetter = placedObject.Base.TryResolve(Core.LinkCacheProvider.LinkCache);
            return placeableObjectGetter is IContainerGetter;
        };
    }
}
