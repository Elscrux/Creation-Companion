using CreationEditor.Skyrim.Avalonia.ViewModels.Record.List;
using ReactiveUI.Avalonia;
namespace CreationEditor.Skyrim.Avalonia.Views.Record.List;

public partial class PlacedList : ReactiveUserControl<PlacedListVM> {
    public PlacedList() {
        InitializeComponent();
    }

    public PlacedList(PlacedListVM placedListVM) : this() => DataContext = placedListVM;
}
