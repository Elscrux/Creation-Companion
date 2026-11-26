using CreationEditor.Skyrim.Avalonia.ViewModels.Record.List;
using ReactiveUI.Avalonia;
namespace CreationEditor.Skyrim.Avalonia.Views.Record.List;

public partial class ExteriorCells : ReactiveUserControl<ExteriorCellsVM> {
    public ExteriorCells() {
        InitializeComponent();
    }

    public ExteriorCells(ExteriorCellsVM vm) : this() => DataContext = vm;
}
