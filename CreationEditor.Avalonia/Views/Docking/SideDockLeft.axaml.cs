using CreationEditor.Avalonia.ViewModels.Docking;
using ReactiveUI.Avalonia;
namespace CreationEditor.Avalonia.Views.Docking;

public partial class SideDockLeft : ReactiveUserControl<SideDockVM>, IDockPreview {
    public SideDockLeft() {
        InitializeComponent();
    }
}
