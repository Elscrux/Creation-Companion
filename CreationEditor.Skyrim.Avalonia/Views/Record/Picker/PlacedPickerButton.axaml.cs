using Avalonia;
using CreationEditor.Avalonia.Views;
using CreationEditor.Skyrim.Avalonia.Resources.Converter;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI.Primitives;
namespace CreationEditor.Skyrim.Avalonia.Views.Record.Picker;

public partial class PlacedPickerButton : ActivatableUserControl {
    [GeneratedStyledProperty] public partial IFormLinkGetter? Placed { get; set; }
    [GeneratedStyledProperty(AddOwnerFrom = typeof(PlacedPicker))] public partial FormKey Cell { get; set; }
    [GeneratedStyledProperty(AddOwnerFrom = typeof(PlacedPicker))] public partial IEnumerable<Type> ScopedTypes { get; set; }
    [GeneratedStyledProperty(AddOwnerFrom = typeof(PlacedPicker))] public partial ILinkCache? LinkCache { get; set; }
    [GeneratedStyledProperty(AddOwnerFrom = typeof(PlacedPicker))] public partial Func<IPlacedGetter, bool> Filter { get; set; }
    [GeneratedStyledProperty] public partial bool IsOpen { get; set; }
    [GeneratedStyledProperty] public partial IObservable<string?>? ButtonText { get; set; }

    public PlacedPickerButton() {
        InitializeComponent();
    }

    protected override void WhenActivated() {
        var placedChanged = PlacedPicker.FormKeyChanged
            .Merge(this.WhenAnyValue(x => x.Placed)
                .Select(x => x?.FormKey ?? FormKey.Null));

        var pickerUpdated = this.WhenAnyValue(
                x => x.LinkCache,
                x => x.Cell,
                (linkCache, cell) => (LinkCache: linkCache, Cell: cell))
            .CombineLatest(placedChanged, (x, placed) => (x.LinkCache, x.Cell, Placed: placed));

        // Update the cell when the cell is not set and placed is set
        pickerUpdated
            .ObserveOnTaskpool()
            .Select(x => {
                if (x.Placed.IsNull || !x.Cell.IsNull || x.LinkCache is null) return FormKey.Null;
                if (!x.LinkCache.TryResolveSimpleContext<IPlacedGetter>(x.Placed, out var placed)) return FormKey.Null;
                if (placed.Parent?.Record is ICellGetter cell) return cell.FormKey;

                return FormKey.Null;
            })
            .Where(x => x != FormKey.Null)
            .ObserveOnGui()
            .SubscribePrimitives(cell => Cell = cell)
            .DisposeWith(ActivatedDisposable);

        // Update button text to the latest placed record
        ButtonText = pickerUpdated
            .ObserveOnTaskpool()
            .Select(x => {
                const string defaultText = "Select";

                if (x is not { LinkCache: not null }) return defaultText;
                if (x.Placed.IsNull) return defaultText;

                // In case the cell can't be resolved, return null to show spinner
                if (!x.LinkCache.TryResolve<ICellGetter>(x.Cell, out var cell)) return null;

                var placed = cell.GetAllPlaced(x.LinkCache).FirstOrDefault(placed => placed.FormKey == x.Placed);
                if (placed is null) return defaultText;

                var placedEditorID = PlacedConverters.ToName.Convert(placed, x.LinkCache) as string;

                var cellEditorID = cell.EditorID;
                return cellEditorID is null
                    ? placedEditorID
                    : $"{cellEditorID}: {placedEditorID}";
            });
    }
}
