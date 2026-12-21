using Avalonia.Input;
using CreationEditor.Avalonia.Services.Record.Editor;
using CreationEditor.Avalonia.ViewModels.Record.Editor;
using CreationEditor.Skyrim.Avalonia.ViewModels.Record.Editor.MajorRecord.Faction;
namespace CreationEditor.Skyrim.Avalonia.Services.Record.Editor;

public sealed class FactionEditorActionsProvider : IRecordEditorActionsProvider {
    public bool CanProvide(IRecordEditorVM editor) => editor is FactionEditorVM;

    public IEnumerable<RecordEditorAction> GetActions(IRecordEditorVM editor) {
        if (editor is not FactionEditorVM factionEditor) return [];
        if (factionEditor.RelationEditorVM is null || factionEditor.RankEditorVM is null) return [];

        return [
            new RecordEditorAction(
                "Faction.AddRelation",
                "Add Relation",
                factionEditor.RelationEditorVM.AddRelationCommand,
                new KeyGesture(Key.R, KeyModifiers.Control)),
            new RecordEditorAction(
                "Faction.AddRank",
                "Add Rank",
                factionEditor.RankEditorVM.AddRankCommand,
                new KeyGesture(Key.R, KeyModifiers.Control | KeyModifiers.Shift)),
        ];
    }
}
