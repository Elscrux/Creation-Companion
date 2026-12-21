using System.Collections;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.Subrecord;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Skyrim.Avalonia.ViewModels.Record.Editor.MajorRecord.Faction;

public sealed partial class RankEditorVM(FactionEditorVM factionEditorVM) : ViewModel {
    public FactionEditorVM FactionEditorVM { get; } = factionEditorVM;

    public int SelectedRankIndex { get; set; }

    [ReactiveCommand]
    private void AddRank() {
        FactionEditorVM.Core.EditableRecord.Ranks.Add(new EditableRank());
    }

    [ReactiveCommand]
    private void RemoveRank(IList ranks) {
        foreach (var rank in ranks.OfType<EditableRank>().ToList()) {
            FactionEditorVM.Core.EditableRecord.Ranks.Remove(rank);
        }
    }

    public static bool CanDrop(object? o) => o is EditableRank;
}
