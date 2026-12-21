using CreationEditor.Avalonia.ViewModels.Record.Editor;
using CreationEditor.Skyrim.Avalonia.ViewModels.Record.Editor.MajorRecord.Faction;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI.Avalonia;
namespace CreationEditor.Skyrim.Avalonia.Views.Record.Editor.MajorRecord.Faction;

public partial class FactionEditorView : ReactiveUserControl<FactionEditorVM> {
    public FactionEditorView() {
        InitializeComponent();
    }

    public FactionEditorView(IRecordEditorVM<Mutagen.Bethesda.Skyrim.Faction, IFactionGetter> vm) : this() => DataContext = vm;
}
