using System.Collections.ObjectModel;
using Avalonia;
using CreationEditor.Avalonia.Views;
using CreationEditor.Avalonia.Views.Record.Picker;
using CreationEditor.Skyrim.Avalonia.Resources.Constants;
using CreationEditor.Skyrim.Avalonia.Resources.Converter;
using DynamicData;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI.Primitives;
namespace CreationEditor.Skyrim.Avalonia.Views.Record.Picker;

public partial class PlacedPicker : ActivatableUserControl {
    public static readonly StyledProperty<FormLink<IMajorRecordGetter>> PlacedLinkProperty
        = AvaloniaProperty.Register<PlacedPicker, FormLink<IMajorRecordGetter>>(nameof(PlacedLink), new FormLink<IMajorRecordGetter>());

    public static readonly StyledProperty<IEnumerable<Type>> ScopedTypesProperty
        = AvaloniaProperty.Register<PlacedPicker, IEnumerable<Type>>(nameof(ScopedTypes), RecordTypeConstants.PlacedTypes);

    public static readonly StyledProperty<Func<IPlacedGetter, bool>> FilterProperty
        = AvaloniaProperty.Register<PlacedPicker, Func<IPlacedGetter, bool>>(nameof(Filter), _ => true);

    public static readonly StyledProperty<IObservable<FormKey>> PlacedChangedProperty
        = AFormKeyPicker.FormKeyChangedProperty.AddOwner<PlacedPicker>();

    public FormLink<IMajorRecordGetter> PlacedLink {
        get => GetValue(PlacedLinkProperty);
        set => SetValue(PlacedLinkProperty, value);
    }

    public IEnumerable<Type> ScopedTypes {
        get => GetValue(ScopedTypesProperty);
        set => SetValue(ScopedTypesProperty, value);
    }

    public Func<IPlacedGetter, bool> Filter {
        get => GetValue(FilterProperty);
        set => SetValue(FilterProperty, value);
    }

    public IObservable<FormKey> PlacedChanged {
        get => GetValue(PlacedChangedProperty);
        set => SetValue(PlacedChangedProperty, value);
    }

    [GeneratedStyledProperty] public partial ILinkCache? LinkCache { get; set; }
    [GeneratedStyledProperty] public partial FormKey PlacedFormKey { get; set; }
    [GeneratedStyledProperty] public partial FormKey Cell { get; set; }
    [GeneratedStyledProperty] public partial ReadOnlyObservableCollection<IMajorRecordGetter> PlacedRecords { get; set; }
    [GeneratedStyledProperty] public partial IPlacedGetter? ResolvedPlaced { get; set; }
    [GeneratedStyledProperty] public partial Func<IMajorRecordIdentifierGetter, ILinkCache?, string?> PlacedNameSelector { get; set; }
    [GeneratedStyledProperty] public partial Func<IMajorRecordIdentifierGetter, ILinkCache?, string?> CellNameSelector { get; set; }

    public PlacedPicker() {
        InitializeComponent();

        PlacedNameSelector = (identifier, linkCache) => {
            if (linkCache is null) return null;
            if (identifier is IPlacedGetter placed) return placed.GetSelfOrBaseEditorID(linkCache);

            if (linkCache.TryResolve<IPlacedGetter>(identifier.FormKey, out var referencedPlaced)) {
                return referencedPlaced.GetSelfOrBaseEditorID(linkCache);
            }

            return null;
        };

        CellNameSelector = (identifier, linkCache) => linkCache is not null && linkCache.TryResolve<ICellGetter>(identifier.FormKey, out var cell)
            ? CellConverters.ToName.Convert(cell, linkCache) as string
            : null;
    }

    protected override void WhenActivated() {
        this.WhenAnyValue(x => x.PlacedFormKey)
            .SubscribePrimitives(placed => PlacedLink.SetTo(placed))
            .DisposeWith(ActivatedDisposable);

        // Initialize cell based on placed on load - after cell is set once, it will be set by the picker itself
        this.WhenAnyValue(
                x => x.LinkCache,
                x => x.PlacedFormKey,
                (linkCache, placed) => (LinkCache: linkCache, Placed: placed))
            .Where(x => x.LinkCache is not null && x.Placed != FormKey.Null)
            .Take(1)
            .ObserveOnTaskpool()
            .Select(x => {
                if (x.LinkCache!.TryResolveSimpleContext<IPlacedGetter>(x.Placed, out var placed)) {
                    return placed.Parent?.Record is ICellGetter cell ? cell.FormKey : FormKey.Null;
                }

                return FormKey.Null;
            })
            .ObserveOnGui()
            .SubscribePrimitives(x => Cell = x)
            .DisposeWith(ActivatedDisposable);

        // Set placed to null when the cell is deselected
        this.WhenAnyValue(x => x.Cell)
            .Skip(1)
            .Buffer(2, 1)
            .SubscribePrimitives(x => {
                if (x is [var prev, var cur] && prev.IsNull != cur.IsNull) {
                    PlacedFormKey = FormKey.Null;
                }
            })
            .DisposeWith(ActivatedDisposable);

        // Refresh list of available placed records when cell changes
        PlacedRecords = this.WhenAnyValue(
                x => x.Cell,
                x => x.Filter,
                x => x.LinkCache,
                (cell, filter, linkCache) => (Cell: cell, Filter: filter, LinkCache: linkCache))
            .DistinctUntilChanged()
            .ObserveOnTaskpool()
            .Select(x => x.LinkCache is not null && x.LinkCache.TryResolve<ICellGetter>(x.Cell, out var record)
                ? record.GetAllPlaced(x.LinkCache)
                    .Where(x.Filter)
                    .Cast<IMajorRecordGetter>()
                    .AsObservableChangeSet()
                : new List<IMajorRecordGetter>()
                    .AsObservableChangeSet())
            .Switch()
            .ToObservableCollection(ActivatedDisposable);

        this.WhenAnyValue(
                x => x.Cell,
                x => x.Filter,
                x => x.LinkCache,
                (cell, filter, linkCache) => (Cell: cell, Filter: filter, LinkCache: linkCache))
            .DistinctUntilChanged()
            .UpdateWhenCollectionChanges(PlacedRecords);

        // Update resolved placed when placed or placed records change
        this.WhenAnyValue(
                x => x.PlacedFormKey,
                x => x.PlacedRecords,
                (placed, placedRecords) => (Placed: placed, PlacedRecords: placedRecords))
            .DistinctUntilChanged()
            .UpdateWhenCollectionChanges(PlacedRecords)
            .ObserveOnTaskpool()
            .Select(x => new List<IMajorRecordGetter>(x.PlacedRecords).Find(y => y.FormKey == x.Placed) as IPlacedGetter)
            .ObserveOnGui()
            .SubscribePrimitives(placed => ResolvedPlaced = placed)
            .DisposeWith(ActivatedDisposable);
    }
}
