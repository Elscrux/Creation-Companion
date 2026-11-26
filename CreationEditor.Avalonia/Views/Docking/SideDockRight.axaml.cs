using CreationEditor.Avalonia.ViewModels.Docking;
using ReactiveUI.Avalonia;
namespace CreationEditor.Avalonia.Views.Docking;

public partial class SideDockRight : ReactiveUserControl<SideDockVM>, IDockPreview {
    public SideDockRight() {
        InitializeComponent();
    }
}
