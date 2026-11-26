using CreationEditor.Avalonia.ViewModels.Docking;
using ReactiveUI.Avalonia;
namespace CreationEditor.Avalonia.Views.Docking;

public partial class SideDock : ReactiveUserControl<SideDockVM>, IDockPreview {
    public SideDock() {
        InitializeComponent();
    }
}
