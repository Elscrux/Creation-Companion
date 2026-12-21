using Avalonia;
using CreationEditor.Avalonia.Views;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI.Primitives;
namespace CreationEditor.Skyrim.Avalonia.Views.Record.Picker;

public partial class TargetPicker : ActivatableUserControl {

    private static readonly StyledProperty<FormKey> ReferenceProperty
        = AvaloniaProperty.Register<TargetPicker, FormKey>(nameof(Reference));

    public FormKey Reference {
        get => GetValue(ReferenceProperty);
        set => SetValue(ReferenceProperty, value);
    }

    [GeneratedStyledProperty] public partial IObservable<string> ButtonText { get; set; }
    [GeneratedStyledProperty] public partial bool IsOpen { get; set; }
    [GeneratedStyledProperty] public partial IList<TargetPickerType> Types { get; set; }
    [GeneratedStyledProperty] public partial TargetPickerType SelectedType { get; set; }
    [GeneratedStyledProperty] public partial ALocationTarget Target { get; set; }
    [GeneratedStyledProperty] public partial ILinkCache LinkCache { get; set; }
    [GeneratedStyledProperty] public partial FormKey Cell { get; set; }
    [GeneratedStyledProperty] public partial FormKey Keyword { get; set; }
    [GeneratedStyledProperty] public partial FormKey Object { get; set; }
    [GeneratedStyledProperty] public partial TargetObjectType ObjectType { get; set; }

    public TargetPicker() {
        InitializeComponent();
    }

    private static string GetEditorOrNone<T>(ILinkCache linkCache, FormKey formKey)
        where T : class, IMajorRecordQueryableGetter, IMajorRecordIdentifierGetter => linkCache.TryResolve<T>(formKey, out var record)
        ? record.EditorID ?? "No EditorID"
        : "None";

    protected override void WhenActivated() {
        // Initialize the target values
        this.WhenAnyValue(x => x.Target)
            .Take(1)
            .SubscribePrimitives(target => {
                SelectedType = TargetToType(target);
                switch (target) {
                    case LocationCell cell:
                        Cell = cell.Link.FormKey;
                        break;
                    case LocationKeyword keyword:
                        Keyword = keyword.Link.FormKey;
                        break;
                    case LocationObjectId objectId:
                        Object = objectId.Link.FormKey;
                        break;
                    case LocationObjectType objectType:
                        ObjectType = objectType.Type;
                        break;
                    case LocationTarget locationTarget:
                        Reference = locationTarget.Link.FormKey;
                        break;
                }
            })
            .DisposeWith(ActivatedDisposable);

        // Update the button text when the target changes
        ButtonText = this.WhenAnyValue(
                x => x.LinkCache,
                x => x.SelectedType,
                x => x.Cell,
                x => x.Reference,
                x => x.PlacedPicker.ResolvedPlaced,
                x => x.Keyword,
                x => x.Object,
                x => x.ObjectType,
                (linkCache, type, cell, reference, placed, keyword, obj, objectType) => (
                    LinkCache: linkCache,
                    Type: type,
                    Cell: cell,
                    Reference: reference,
                    Placed: placed,
                    Keyword: keyword,
                    Object: obj,
                    ObjectType: objectType))
            .ObserveOnTaskpool()
            .Select(x => x.Type switch {
                TargetPickerType.Cell => $"Cell: {GetEditorOrNone<ICellGetter>(x.LinkCache, x.Cell)}",
                TargetPickerType.LinkedRef => $"Linked Reference: {GetEditorOrNone<IKeywordGetter>(x.LinkCache, x.Keyword)}",
                TargetPickerType.Object => $"Object: {GetEditorOrNone<IObjectIdGetter>(x.LinkCache, x.Object)}",
                TargetPickerType.ObjectType => $"Type: {x.ObjectType}",
                TargetPickerType.Self => "Self",
                TargetPickerType.PackageStart => "Package Start",
                TargetPickerType.EditorLocation => "Editor Location",
                TargetPickerType.Reference => "Reference: " + (x.Placed?.GetSelfOrBaseEditorID(x.LinkCache)
                 ?? x.Reference.ToLinkGetter<IPlacedGetter>().GetSelfOrBaseEditorID(x.LinkCache)
                 ?? "None"),
                _ => throw new ArgumentOutOfRangeException(nameof(x), x, null),
            });

        // Update the target to the selected type when the dialog closes. WhenAnyValue emits the
        // current value on subscription, which must not overwrite the bound target, so the initial
        // emission is skipped and only real close transitions trigger an update.
        this.WhenAnyValue(x => x.IsOpen)
            .WhereFalse()
            .Skip(1)
            .CombineLatest(this.WhenAnyValue(x => x.SelectedType), (_, type) => type)
            .SubscribePrimitives(type => {
                Target = type switch {
                    TargetPickerType.Cell => new LocationCell { Link = new FormLink<ICellGetter>(Cell) },
                    TargetPickerType.LinkedRef => new LocationKeyword { Link = new FormLink<IKeywordGetter>(Keyword) },
                    TargetPickerType.Object => new LocationObjectId { Link = new FormLink<IObjectIdGetter>(Object) },
                    TargetPickerType.ObjectType => new LocationObjectType { Type = ObjectType },
                    TargetPickerType.Self => new LocationFallback { Type = LocationTargetRadius.LocationType.NearSelf },
                    TargetPickerType.PackageStart => new LocationFallback { Type = LocationTargetRadius.LocationType.NearPackageStart },
                    TargetPickerType.EditorLocation => new LocationFallback { Type = LocationTargetRadius.LocationType.NearEditorLocation },
                    TargetPickerType.Reference => new LocationTarget { Link = new FormLink<IPlacedGetter>(Reference) },
                    _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
                };
            })
            .DisposeWith(ActivatedDisposable);
    }

    private static TargetPickerType TargetToType(ALocationTarget target) {
        return target switch {
            LocationCell => TargetPickerType.Cell,
            LocationKeyword => TargetPickerType.LinkedRef,
            LocationObjectId => TargetPickerType.Object,
            LocationObjectType => TargetPickerType.ObjectType,
            LocationTarget => TargetPickerType.Reference,
            LocationFallback locationFallback => locationFallback.Type switch {
                LocationTargetRadius.LocationType.AliasForReference => TargetPickerType.ReferenceAlias,
                LocationTargetRadius.LocationType.AliasForLocation => TargetPickerType.LocationAlias,
                LocationTargetRadius.LocationType.AtPackageLocation => TargetPickerType.PackageLocation,
                LocationTargetRadius.LocationType.NearEditorLocation => TargetPickerType.EditorLocation,
                LocationTargetRadius.LocationType.NearPackageStart => TargetPickerType.PackageStart,
                LocationTargetRadius.LocationType.NearSelf => TargetPickerType.Self,
                LocationTargetRadius.LocationType.NearReference => TargetPickerType.Reference,
                LocationTargetRadius.LocationType.InCell => TargetPickerType.Cell,
                LocationTargetRadius.LocationType.ObjectID => TargetPickerType.Object,
                LocationTargetRadius.LocationType.ObjectType => TargetPickerType.ObjectType,
                LocationTargetRadius.LocationType.LinkedReference => TargetPickerType.LinkedRef,
                _ => throw new InvalidOperationException(),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(target)),

        };
    }
}
