using CreationEditor.Avalonia.ViewModels.Docking;
using ReactiveUI.Avalonia;
namespace CreationEditor.Avalonia.Views.Docking;

public partial class DocumentDock : ReactiveUserControl<DocumentDockVM>, IDockPreview {
    public DocumentDock() {
        InitializeComponent();
    }

    public DocumentDock(DocumentDockVM vm) : this() => DataContext = vm;
}
