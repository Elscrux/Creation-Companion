using System.Collections;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.Subrecord;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Skyrim.Avalonia.ViewModels.Record.Editor.MajorRecord.Faction;

public sealed partial class RelationEditorVM : ViewModel {
    public FactionEditorVM FactionEditorVM { get; }

    public int SelectedRelationIndex { get; set; }
    public Func<FormKey, string?, bool>? RecordFilter { get; }

    public RelationEditorVM(FactionEditorVM factionEditorVM) {
        FactionEditorVM = factionEditorVM;
        RecordFilter = (formKey, _) => CanAdd(formKey);
    }

    [ReactiveCommand]
    private void AddRelation() {
        var relation = new EditableRelation {
            Reaction = CombatReaction.Neutral,
        };
        FactionEditorVM.Core.EditableRecord.Relations.Add(relation);
    }

    [ReactiveCommand]
    private void RemoveRelation(IList relations) {
        foreach (var relation in relations.OfType<EditableRelation>().ToList()) {
            FactionEditorVM.Core.EditableRecord.Relations.Remove(relation);
        }
    }

    private bool CanAdd(FormKey formKey) {
        return !FactionEditorVM.Core.EditableRecord.Relations.Select(x => x.TargetFormKey).Contains(formKey);
    }

    public bool CanDrop(object o) => o is EditableRelation relation && CanAdd(relation.TargetFormKey);
}
