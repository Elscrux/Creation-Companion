using CreationEditor.Skyrim.Avalonia.ViewModels.Record.List;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Skyrim.Avalonia.ViewModels.Record.Browser;

public interface ICellBrowserVM : IMultipleDisposables {
    InteriorCellsVM InteriorCellsVM { get; }
    ExteriorCellsVM ExteriorCellsVM { get; }
    PlacedListVM PlacedListVM { get; }

    int SelectedTab { get; set; }

    bool ShowPlaced { get; set; }
    ReactiveCommand<RxVoid, RxVoid> ToggleShowPlacedCommand { get; }
}
