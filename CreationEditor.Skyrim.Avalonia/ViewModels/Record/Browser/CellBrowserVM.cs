using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Skyrim.Avalonia.ViewModels.Record.List;
using Mutagen.Bethesda.Plugins;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Skyrim.Avalonia.ViewModels.Record.Browser;

public sealed partial class CellBrowserVM : ViewModel, ICellBrowserVM {
    public InteriorCellsVM InteriorCellsVM { get; }
    public ExteriorCellsVM ExteriorCellsVM { get; }
    public PlacedListVM PlacedListVM { get; }

    [Reactive] public partial int SelectedTab { get; set; }
    [Reactive] public partial bool ShowPlaced { get; set; }

    public CellBrowserVM(
        InteriorCellsVM interiorCellsVM,
        ExteriorCellsVM exteriorCellsVM,
        PlacedListVM placedListVM) {
        InteriorCellsVM = interiorCellsVM.DisposeWith(Disposables);
        ExteriorCellsVM = exteriorCellsVM.DisposeWith(Disposables);
        PlacedListVM = placedListVM.DisposeWith(Disposables);

        this.WhenAnyValue(x => x.PlacedListVM.PlacedProvider.CellFormKey)
            .Where(x => x != FormKey.Null)
            .Take(1)
            .SubscribePrimitives(_ => ShowPlaced = true)
            .DisposeWith(Disposables);

        this.WhenAnyValue(
                x => x.InteriorCellsVM.RecordListVM.SelectedRecord,
                x => x.ExteriorCellsVM.RecordListVM.SelectedRecord,
                (interiorCell, exteriorCell)
                    => SelectedTab == 0 ? interiorCell : exteriorCell)
            .ThrottleMedium()
            .SubscribePrimitives(cell => PlacedListVM.PlacedProvider.CellFormKey = cell?.Record.FormKey ?? FormKey.Null)
            .DisposeWith(Disposables);
    }

    [ReactiveCommand]
    private void ToggleShowPlaced() => ShowPlaced = !ShowPlaced;
}
