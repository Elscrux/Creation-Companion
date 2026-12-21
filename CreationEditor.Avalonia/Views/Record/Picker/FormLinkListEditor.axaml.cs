using System.Collections;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using DynamicData;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.Views.Record.Picker;

/// <summary>
/// Edits a list of form links with a picker per row.
/// Edits replace the list items, so the list wiring of editable records journals every change.
/// </summary>
public partial class FormLinkListEditor : ActivatableUserControl {
    [GeneratedStyledProperty] public partial IList? Items { get; set; }
    [GeneratedStyledProperty] public partial IEnumerable? ScopedTypes { get; set; }
    [GeneratedStyledProperty] public partial ILinkCache? LinkCache { get; set; }

    private static readonly ConcurrentDictionary<Type, Func<FormKey, object>> LinkFactories = new();

    public static readonly DirectProperty<FormLinkListEditor, ReadOnlyObservableCollection<FormLinkRow>> RowsProperty =
        AvaloniaProperty.RegisterDirect<FormLinkListEditor, ReadOnlyObservableCollection<FormLinkRow>>(
            nameof(Rows),
            o => o.Rows);

    public ReadOnlyObservableCollection<FormLinkRow> Rows {
        get;
        private set => SetAndRaise(RowsProperty, ref field, value);
    }

    /// <summary>
    /// Creates a new empty link for the attached list, used by the add list shortcut.
    /// </summary>
    public Func<object> LinkFactory => () => CreateLink(FormKey.Null);

    public FormLinkListEditor() {
        InitializeComponent();

        Rows = new ReadOnlyObservableCollection<FormLinkRow>([]);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e) {
        base.OnPropertyChanged(e);
        if (e.Property == ItemsProperty) {
            ObserveItems(e.NewValue as IList);
        }
    }

    private void ObserveItems(IList? items) {
        ActivatedDisposable.Clear();
        if (items is null) {
            Rows = new ReadOnlyObservableCollection<FormLinkRow>([]);
            return;
        }

        // Every list change is captured as a snapshot, which the collection diffs against the previous state
        var itemSnapshots = items is INotifyCollectionChanged observable
            ? observable.WhenCollectionChanges().Select(_ => items.Cast<object>().ToList())
            : Signal.Return(items.Cast<object>().ToList());

        Rows = itemSnapshots.ToObservableCollection(item => CreateRow(GetFormKey(item)), ActivatedDisposable, out var rowChanges);

        // Row edits write back to the list, replacing items so the list wiring journals every change.
        // MergeMany subscribes per row and disposes when the row leaves the collection.
        rowChanges
            .MergeMany(row => row.WhenAnyValue(x => x.FormKey).Skip(1).Select(_ => row))
            .SubscribePrimitives(WriteBack)
            .DisposeWith(ActivatedDisposable);
    }

    private FormLinkRow CreateRow(FormKey formKey) => new(formKey);

    /// <summary>
    /// Appends a new empty link to the list.
    /// </summary>
    public void AddRow() {
        Items?.Add(CreateLink(FormKey.Null));
    }

    /// <summary>
    /// Removes the list items of the given rows.
    /// </summary>
    [ReactiveCommand]
    public void RemoveRows(IEnumerable? rows) {
        if (rows is null) return;

        foreach (var row in rows.OfType<FormLinkRow>().ToList()) {
            RemoveRow(row);
        }
    }

    /// <summary>
    /// Removes the list item of the given row.
    /// </summary>
    public void RemoveRow(FormLinkRow row) {
        if (Items is null) return;

        var index = Rows.IndexOf(row);
        if (index < 0) return;

        Items.RemoveAt(index);
    }

    private void WriteBack(FormLinkRow row) {
        if (Items is null) return;

        var index = Rows.IndexOf(row);
        if (index < 0) return;

        // The row was updated from a replaced item, e.g. by an undo, so the list is already up to date
        if (GetFormKey(Items[index]!) == row.FormKey) return;

        Items[index] = CreateLink(row.FormKey);
    }

    private object CreateLink(FormKey formKey) {
        if (Items is null) throw new InvalidOperationException("No list attached to the editor");

        var factory = LinkFactories.GetOrAdd(Items.GetType(), CreateLinkFactory);
        return factory(formKey);
    }

    private static Func<FormKey, object> CreateLinkFactory(Type listType) {
        var elementType = ExtractListElementType(listType);

        if (!elementType.IsGenericType) {
            throw new InvalidOperationException($"Unsupported list element type {elementType}");
        }

        var definitionName = elementType.GetGenericTypeDefinition().Name;
        var linkDefinition = definitionName switch {
            "IFormLinkGetter`1" => typeof(FormLink<>),
            "IFormLinkNullableGetter`1" => typeof(FormLinkNullable<>),
            _ => throw new InvalidOperationException($"Unsupported list element type {elementType}"),
        };
        var linkType = linkDefinition.MakeGenericType(elementType.GetGenericArguments()[0]);

        var constructor = linkType.GetConstructor([typeof(FormKey)])
         ?? linkType.GetConstructor([typeof(FormKey?)])
         ?? throw new InvalidOperationException($"No form key constructor found on {linkType}");
        return formKey => constructor.Invoke([formKey]);
    }

    private static Type ExtractListElementType(Type listType) {
        return listType.GetInterfaces()
                .Concat([listType])
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IList<>))
                .Select(i => i.GetGenericArguments()[0])
                .FirstOrDefault()
         ?? throw new InvalidOperationException($"List type {listType} does not implement IList<T>");
    }

    private static FormKey GetFormKey(object? item) => (item as IFormKeyGetter)?.FormKey ?? FormKey.Null;
}

/// <summary>
/// Row of a <see cref="FormLinkListEditor"/>, holding the form key of one list item for binding.
/// </summary>
public sealed class FormLinkRow(FormKey formKey) : INotifyPropertyChanged {
    public FormKey FormKey {
        get;
        set {
            if (field == value) return;

            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FormKey)));
        }
    } = formKey;

    public event PropertyChangedEventHandler? PropertyChanged;
}
