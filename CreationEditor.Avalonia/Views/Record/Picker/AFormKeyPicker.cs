using System.Collections;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using CreationEditor.Avalonia.Comparer;
using CreationEditor.Avalonia.Constants;
using CreationEditor.Avalonia.Models.Mod;
using CreationEditor.Avalonia.Models.Selectables;
using DynamicData;
using Loqui;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Noggog;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.Views.Record.Picker;

[TemplatePart(Name = EditorIDBoxName, Type = typeof(TextBox))]
[TemplatePart(Name = FormKeyBoxName, Type = typeof(TextBox))]
public partial class AFormKeyPicker : ActivatableTemplatedControl {
    private const string EditorIDBoxName = "PART_EditorIDBox";
    private const string FormKeyBoxName = "PART_FormKeyBox";

    private enum UpdatingType { None, FormKey, EditorID, FormStr }
    private UpdatingType _updating;

    public enum FormKeyPickerSearchMode {
        None,
        EditorID,
        FormKey,
    }

    [GeneratedStyledProperty] public partial ILinkCache? LinkCache { get; set; }

    [GeneratedStyledProperty] public partial IEnumerable? ScopedTypes { get; set; }

    /// <summary>
    /// todo too many scoped records break the observable filter flow
    /// </summary>
    [GeneratedStyledProperty] public partial IList<IMajorRecordGetter>? ScopedRecords { get; set; }

    [GeneratedStyledProperty] public partial ReadOnlyObservableCollection<TypeItem> SelectableTypes { get; set; }

    [GeneratedStyledProperty] public partial IObservable<bool> AnyTypeSelected { get; set; }

    [GeneratedStyledProperty] public partial ReadOnlyObservableCollection<ModItem> SelectableMods { get; set; }

    [GeneratedStyledProperty] public partial IObservable<bool> AnyModSelected { get; set; }

    [GeneratedStyledProperty] public partial Func<FormKey, string?, bool>? Filter { get; set; }

    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial bool Found { get; set; }

    [GeneratedStyledProperty] public partial bool Processing { get; set; }

    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial FormKey FormKey { get; set; }

    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial FormLinkInformation FormLink { get; set; }

    [GeneratedStyledProperty(DefaultValue = "", DefaultBindingMode = BindingMode.TwoWay)]
    public partial string FormKeyStr { get; set; }

    [GeneratedStyledProperty(DefaultValue = "", DefaultBindingMode = BindingMode.TwoWay)]
    public partial string EditorID { get; set; }

    [GeneratedStyledProperty(DefaultValue = true)]
    public partial bool MissingMeansError { get; set; }

    [GeneratedStyledProperty] public partial bool MissingMeansNull { get; set; }

    public StatusIndicatorState Status {
        get;
        protected set => SetAndRaise(StatusProperty, ref field, value);
    }
    public static readonly DirectProperty<AFormKeyPicker, StatusIndicatorState> StatusProperty =
        AvaloniaProperty.RegisterDirect<AFormKeyPicker, StatusIndicatorState>(nameof(StatusProperty), picker => picker.Status);

    public string StatusString {
        get;
        protected set => SetAndRaise(StatusStringProperty, ref field, value);
    } = string.Empty;

    public static readonly DirectProperty<AFormKeyPicker, string> StatusStringProperty =
        AvaloniaProperty.RegisterDirect<AFormKeyPicker, string>(nameof(StatusString), picker => picker.StatusString);

    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial ICommand PickerClickCommand { get; set; }

    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.OneWayToSource)]
    public partial IObservable<FormKey> FormKeyChanged { get; set; }

    [GeneratedStyledProperty] public partial bool InSearchMode { get; set; }

    private readonly Signal<FormKey> _formKeyChanged = new();

    public FormKeyPickerSearchMode SearchMode {
        get;
        protected set {
            SetAndRaise(SearchModeProperty, ref field, value);
            InSearchMode = field switch {
                FormKeyPickerSearchMode.None => false,
                _ => true,
            };
        }
    } = FormKeyPickerSearchMode.None;
    public static readonly DirectProperty<AFormKeyPicker, FormKeyPickerSearchMode> SearchModeProperty =
        AvaloniaProperty.RegisterDirect<AFormKeyPicker, FormKeyPickerSearchMode>(nameof(SearchMode), picker => picker.SearchMode);

    [GeneratedStyledProperty] public partial bool CollectingRecords { get; set; }

    #region Theming
    public Brush ProcessingSpinnerForeground {
        get => GetValue(ProcessingSpinnerForegroundProperty);
        set => SetValue(ProcessingSpinnerForegroundProperty, value);
    }
    public static readonly StyledProperty<Brush> ProcessingSpinnerForegroundProperty =
        AvaloniaProperty.Register<AFormKeyPicker, Brush>(nameof(ProcessingSpinnerForeground), new SolidColorBrush(Color.FromArgb(255, 0, 255, 255)));

    public Color ProcessingSpinnerGlow {
        get => GetValue(ProcessingSpinnerGlowProperty);
        set => SetValue(ProcessingSpinnerGlowProperty, value);
    }
    public static readonly StyledProperty<Color> ProcessingSpinnerGlowProperty =
        AvaloniaProperty.Register<AFormKeyPicker, Color>(nameof(ProcessingSpinnerGlow), Color.FromArgb(255, 0, 255, 255));

    public ISolidColorBrush ErrorBrush {
        get => GetValue(ErrorBrushProperty);
        set => SetValue(ErrorBrushProperty, value);
    }
    public static readonly StyledProperty<ISolidColorBrush> ErrorBrushProperty =
        AvaloniaProperty.Register<AFormKeyPicker, ISolidColorBrush>(nameof(ErrorBrush), StandardBrushes.InvalidBrush);

    public ISolidColorBrush SuccessBrush {
        get => GetValue(SuccessBrushProperty);
        set => SetValue(SuccessBrushProperty, value);
    }
    public static readonly StyledProperty<ISolidColorBrush> SuccessBrushProperty =
        AvaloniaProperty.Register<AFormKeyPicker, ISolidColorBrush>(nameof(SuccessBrush), StandardBrushes.ValidBrush);

    public ISolidColorBrush PassiveBrush {
        get => GetValue(PassiveBrushProperty);
        set => SetValue(PassiveBrushProperty, value);
    }
    public static readonly StyledProperty<ISolidColorBrush> PassiveBrushProperty =
        AvaloniaProperty.Register<AFormKeyPicker, ISolidColorBrush>(nameof(PassiveBrush), Brushes.Orange);

    [GeneratedStyledProperty(DefaultValue = true, DefaultBindingMode = BindingMode.TwoWay)]
    public partial bool AllowsSearchMode { get; set; }

    public IList? ApplicableEditorIDs {
        get;
        protected set => SetAndRaise(ApplicableEditorIDsProperty, ref field, value);
    }
    public static readonly DirectProperty<AFormKeyPicker, IList?> ApplicableEditorIDsProperty =
        AvaloniaProperty.RegisterDirect<AFormKeyPicker, IList?>(nameof(ApplicableEditorIDs), picker => picker.ApplicableEditorIDs);

    public Func<IMajorRecordIdentifierGetter, ILinkCache?, string?> NameSelector {
        get => GetValue(NameSelectorProperty);
        set => SetValue(NameSelectorProperty, value);
    }
    public static readonly StyledProperty<Func<IMajorRecordIdentifierGetter, ILinkCache?, string?>> NameSelectorProperty =
        AvaloniaProperty.Register<AFormKeyPicker, Func<IMajorRecordIdentifierGetter, ILinkCache?, string?>>(nameof(NameSelector),
            (record, _) => record.EditorID);

    [GeneratedStyledProperty] public partial bool ViewingAllowedTypes { get; set; }
    #endregion

    private sealed record State(StatusIndicatorState Status, string Text, FormKey FormKey, string EditorID);

    protected AFormKeyPicker() => FormKeyChanged = _formKeyChanged;

    [ReactiveCommand]
    public void ToggleViewAllowedTypes() => ViewingAllowedTypes = !ViewingAllowedTypes;

    [ReactiveCommand]
    public void Clear() {
        FormKey = FormKey.Null;
        Status = StatusIndicatorState.Passive;
        Found = false;
    }

    private const string LocatedRecord = "Located record";
    private const string LinkCacheMissing = "No LinkCache is provided for lookup";
    private const string FormKeyNull = "FormKey is null. No lookup required";
    private const string RecordNotResolved = "Could not resolve record";
    private const string RecordFiltered = "Record filtered out";

    protected override void WhenActivated() {
        SelectableTypes = this.WhenAnyValue(x => x.ScopedTypes)
            .Select(x => GetMajorTypes(x).AsObservableChangeSet())
            .SwitchTo()
            .ToObservableCollection(x => new TypeItem { Type = x, IsSelected = true }, ActivatedDisposable);

        var selectedTypesChanged = this.WhenAnyValue(x => x.SelectableTypes)
            .CombineLatest(SelectableTypes.SelectionChanged().StartWith(RxVoid.Default), (types, _) => types);

        AnyTypeSelected = selectedTypesChanged
            .Select(x => x.Any(typeItem => typeItem.IsSelected))
            .Replay(1)
            .RefCount();

        SelectableMods = LinqExtensions.WhereNotNull(this.WhenAnyValue(x => x.LinkCache))
            .Select(linkCache => linkCache.ListedOrder.AsObservableChangeSet())
            .SwitchTo()
            .ToObservableCollection(x => new ModItem(x.ModKey) { IsSelected = true }, ActivatedDisposable);

        var selectedModsChanged = this.WhenAnyValue(x => x.SelectableMods)
            .CombineLatest(SelectableMods.SelectionChanged(), (mods, _) => mods);

        AnyModSelected = selectedModsChanged
            .Select(x => x.Any(modItem => modItem.IsSelected))
            .Replay(1)
            .RefCount();

        var scopedRecordsCollection = this.WhenAnyValue(x => x.ScopedRecords)
            .Select(idents => (idents ?? []).AsObservableChangeSet())
            .SwitchTo()
            .ToObservableCollection(ActivatedDisposable);

        var scopedRecordsChanged = this.WhenAnyValue(x => x.ScopedRecords)
            .UpdateWhenCollectionChanges(scopedRecordsCollection);

        this.WhenAnyValue(x => x.FormKey)
            .DistinctUntilChanged()
            .SubscribePrimitives(formKey => _formKeyChanged.OnNext(formKey))
            .DisposeWith(ActivatedDisposable);

        this.WhenAnyValue(x => x.FormKey)
            .DistinctUntilChanged()
            .CombineLatest(
                this.WhenAnyValue(x => x.LinkCache),
                selectedTypesChanged,
                scopedRecordsChanged,
                (form, linkCache, types, scopedRecords)
                    => (FormKey: form,
                        LinkCache: linkCache,
                        Types: types,
                        ScopedRecords: scopedRecords))
            .Where(_ => _updating is UpdatingType.None or UpdatingType.FormKey)
            .Do(x => {
                UpdateFormLink(x.FormKey, x.LinkCache, x.Types);
                _updating = UpdatingType.FormKey;
                if (!Processing) {
                    Processing = true;
                }
            })
            .ThrottleShort()
            .ObserveOnTaskpool()
            .Select(x => {
                try {
                    if (x.LinkCache is null) {
                        return new State(StatusIndicatorState.Passive, LinkCacheMissing, FormKey.Null, string.Empty);
                    }
                    if (x.FormKey.IsNull) {
                        return new State(StatusIndicatorState.Passive, FormKeyNull, FormKey.Null, string.Empty);
                    }

                    IMajorRecordIdentifierGetter? record = null;
                    if (x.ScopedRecords is not null) {
                        record = x.ScopedRecords.FirstOrDefault(ident => ident.FormKey == x.FormKey);
                    } else if (x.LinkCache.TryResolve(x.FormKey, EnabledTypes(x.Types), out var resolvedRecord)) {
                        record = resolvedRecord;
                    }

                    if (record is null) {
                        return new State(StatusIndicatorState.Failure, RecordNotResolved, x.FormKey, string.Empty);
                    }

                    return new State(StatusIndicatorState.Success, LocatedRecord, x.FormKey, record.EditorID ?? string.Empty);
                } catch (Exception ex) {
                    return new State(StatusIndicatorState.Failure, ex.ToString(), FormKey.Null, string.Empty);
                }
            })
            .StartWith(new State(StatusIndicatorState.Passive, FormKeyNull, FormKey.Null, string.Empty))
            .ObserveOnGui()
            .Do(rec => {
                if (Processing) Processing = false;
                if (StatusString != rec.Text) StatusString = rec.Text;
                if (Status != rec.Status) Status = rec.Status;

                if (rec.Status == StatusIndicatorState.Success) {
                    if (EditorID != rec.EditorID) {
                        EditorID = rec.EditorID;
                    }

                    var formKeyStr = rec.FormKey.ToString();
                    if (formKeyStr != FormKeyStr) {
                        FormKeyStr = formKeyStr;
                    }

                    if (!Found) {
                        Found = true;
                    }
                } else {
                    if (EditorID != string.Empty) {
                        EditorID = string.Empty;
                    }

                    var formKeyStr = rec.FormKey.IsNull ? string.Empty : rec.FormKey.ToString();
                    if (FormKeyStr != formKeyStr) {
                        FormKeyStr = formKeyStr;
                    }

                    if (Found) {
                        Found = false;
                    }
                }
            })
            .Do(_ => _updating = UpdatingType.None)
            .SubscribePrimitives()
            .DisposeWith(ActivatedDisposable);

        this.WhenAnyValue(x => x.EditorID)
            .Skip(2)
            .DistinctUntilChanged()
            .CombineLatest(
                this.WhenAnyValue(
                    x => x.LinkCache,
                    x => x.Filter),
                selectedTypesChanged,
                scopedRecordsChanged,
                (editorId, sources, types, scopedRecords)
                    => (EditorID: editorId,
                        LinkCache: sources.Property1,
                        Filter: sources.Property2,
                        Types: types,
                        ScopedRecords: scopedRecords))
            .Where(_ => _updating is UpdatingType.None or UpdatingType.EditorID)
            .Do(_ => {
                _updating = UpdatingType.EditorID;
                if (!Processing) {
                    Processing = true;
                }
            })
            .ThrottleShort()
            .ObserveOnTaskpool()
            .Select(x => {
                try {
                    if (x.LinkCache is null) {
                        return new State(StatusIndicatorState.Passive, LinkCacheMissing, FormKey.Null, string.Empty);
                    }
                    if (string.IsNullOrWhiteSpace(x.EditorID)) {
                        return new State(StatusIndicatorState.Passive, "EditorID is empty. No lookup required", FormKey.Null, string.Empty);
                    }

                    var formKey = FormKey.Null;
                    if (x.ScopedRecords is not null) {
                        formKey = x.ScopedRecords.FirstOrDefault(ident => ident.EditorID == x.EditorID)?.FormKey ?? FormKey.Null;
                    } else if (x.LinkCache.TryResolveIdentifier(x.EditorID, EnabledTypes(x.Types), out var resolvedFormKey)) {
                        formKey = resolvedFormKey;
                    }

                    if (formKey.IsNull) {
                        return new State(StatusIndicatorState.Failure, RecordNotResolved, formKey, x.EditorID);
                    }

                    if (x.Filter is not null && !x.Filter(formKey, x.EditorID)) {
                        return new State(StatusIndicatorState.Passive, RecordFiltered, formKey, x.EditorID);
                    }

                    return new State(StatusIndicatorState.Success, LocatedRecord, formKey, x.EditorID);
                } catch (Exception ex) {
                    return new State(StatusIndicatorState.Failure, ex.ToString(), FormKey.Null, string.Empty);
                }
            })
            .ObserveOnGui()
            .Do(rec => {
                if (Processing) {
                    Processing = false;
                }

                if (StatusString != rec.Text) {
                    StatusString = rec.Text;
                }

                if (Status != rec.Status) {
                    Status = rec.Status;
                }

                if (rec.Status == StatusIndicatorState.Success) {
                    if (FormKey != rec.FormKey) {
                        FormKey = rec.FormKey;
                    }

                    if (!Found) {
                        Found = true;
                    }
                } else {
                    if (!FormKey.IsNull) {
                        FormKey = FormKey.Null;
                    }

                    if (FormKeyStr != string.Empty) {
                        FormKeyStr = string.Empty;
                    }

                    if (Found) {
                        Found = false;
                    }
                }
            })
            .Do(_ => _updating = UpdatingType.None)
            .SubscribePrimitives()
            .DisposeWith(ActivatedDisposable);

        var formKeyStrChanged = this.WhenAnyValue(x => x.FormKeyStr);

        formKeyStrChanged
            .Skip(2)
            .Select(x => x.Trim())
            .DistinctUntilChanged()
            .CombineLatest(
                this.WhenAnyValue(
                    x => x.LinkCache,
                    x => x.Filter,
                    x => x.MissingMeansError,
                    x => x.MissingMeansNull),
                selectedTypesChanged,
                scopedRecordsChanged,
                (str, sources, types, scopedRecords)
                    => (Raw: str,
                        LinkCache: sources.Property1,
                        Filter: sources.Property2,
                        Types: types,
                        ScopedRecords: scopedRecords,
                        MissingMeansError: sources.Property3,
                        MissingMeansNull: sources.Property4))
            .Where(_ => _updating is UpdatingType.None or UpdatingType.FormStr)
            .Do(_ => {
                _updating = UpdatingType.FormStr;
                if (!Processing) {
                    Processing = true;
                }
            })
            .ThrottleShort()
            .ObserveOnTaskpool()
            .Select(x => {
                try {
                    if (string.IsNullOrWhiteSpace(x.Raw)) {
                        return new State(StatusIndicatorState.Passive, "Input is empty.  No lookup required", FormKey.Null, string.Empty);
                    }

                    if (FormKey.TryFactory(x.Raw, out var formKey)) {
                        if (x.LinkCache is null) {
                            return new State(StatusIndicatorState.Success, "Valid FormKey", formKey, string.Empty);
                        }

                        IMajorRecordIdentifierGetter? record = null;
                        if (x.ScopedRecords is not null) {
                            record = x.ScopedRecords.FirstOrDefault(ident => ident.FormKey == formKey);
                        } else if (x.LinkCache.TryResolve(formKey, EnabledTypes(x.Types), out var resolvedRecord)) {
                            record = resolvedRecord;
                        }

                        if (record is null) {
                            return new State(
                                x.MissingMeansError ? StatusIndicatorState.Failure : StatusIndicatorState.Success,
                                RecordNotResolved,
                                x.MissingMeansNull ? FormKey.Null : formKey,
                                string.Empty);
                        }

                        var editorID = record.EditorID ?? string.Empty;
                        if (x.Filter is not null && !x.Filter(formKey, editorID)) {
                            return new State(StatusIndicatorState.Passive, RecordFiltered, formKey, editorID);
                        }

                        return new State(StatusIndicatorState.Success, LocatedRecord, formKey, editorID);
                    }

                    if (x.LinkCache is null) {
                        return new State(StatusIndicatorState.Passive, LinkCacheMissing, FormKey.Null, string.Empty);
                    }

                    // todo update based on https://github.com/Mutagen-Modding/Mutagen/blob/dev/Mutagen.Bethesda.WPF/Plugins/AFormKeyPicker.cs
                    // if (!FormID.TryFactory(x.Raw, out var formID) || x.LinkCache.ListedOrder.Count < formID.ModIndex.ID) {
                    //     return new State(StatusIndicatorState.Failure, RecordNotResolved, FormKey.Null, string.Empty);
                    // }

                    // var targetMod = x.LinkCache.ListedOrder[formID.ModIndex.ID];
                    // formKey = new FormKey(targetMod.ModKey, formID.ID);
                    return x.LinkCache.TryResolveIdentifier(formKey, EnabledTypes(x.Types), out var editorId)
                        ? new State(StatusIndicatorState.Success, LocatedRecord, formKey, editorId ?? string.Empty)
                        : new State(StatusIndicatorState.Failure, RecordNotResolved, FormKey.Null, string.Empty);

                } catch (Exception ex) {
                    return new State(StatusIndicatorState.Failure, ex.ToString(), FormKey.Null, string.Empty);
                }
            })
            .ObserveOnGui()
            .Do(rec => {
                if (Processing) Processing = false;
                if (StatusString != rec.Text) StatusString = rec.Text;
                if (Status != rec.Status) Status = rec.Status;

                if (rec.Status == StatusIndicatorState.Success) {
                    if (FormKey != rec.FormKey) {
                        FormKey = rec.FormKey;
                    }

                    var formKeyStr = rec.FormKey.ToString();
                    if (FormKeyStr != formKeyStr) {
                        FormKeyStr = formKeyStr;
                    }

                    if (EditorID != rec.EditorID) {
                        EditorID = rec.EditorID;
                    }

                    if (!Found) {
                        Found = true;
                    }
                } else {
                    if (FormKey != rec.FormKey) {
                        FormKey = rec.FormKey;
                    }

                    if (EditorID != string.Empty) {
                        EditorID = string.Empty;
                    }

                    if (Found) {
                        Found = false;
                    }
                }
            })
            .Do(_ => _updating = UpdatingType.None)
            .SubscribePrimitives()
            .DisposeWith(ActivatedDisposable);

        ApplicableEditorIDs = this.WhenAnyValue(x => x.LinkCache)
            .WrapInProgressMarker(linkCacheChanged => {
                    var recordsInScope = linkCacheChanged
                        .ThrottleMedium()
                        .CombineLatest(
                            selectedModsChanged,
                            selectedTypesChanged,
                            scopedRecordsChanged,
                            (linkCache, selectedMods, enabledTypes, scopedRecords)
                                => (LinkCache: linkCache,
                                    SelectedMods: selectedMods,
                                    Types: enabledTypes,
                                    ScopedRecords: scopedRecords))
                        .ObserveOnTaskpool()
                        .Select(x => {
                            if (x.LinkCache is null) return Signal.Empty<IMajorRecordIdentifierGetter>();

                            var enabledTypes = EnabledTypes(x.Types).ToArray();
                            if (enabledTypes is []) return Signal.Empty<IMajorRecordIdentifierGetter>();

                            if (x.ScopedRecords is not null) return x.ScopedRecords.Where(r => r.Type.InheritsFromAny(enabledTypes)).ToObservable();

                            return Signal.Create<IMajorRecordIdentifierGetter>(async (obs, cancel) => {
                                try {
                                    var selectedMods = x.SelectedMods.Where(modItem => modItem.IsSelected).Select(modItem => modItem.ModKey).ToHashSet();
                                    foreach (var item in x.LinkCache.AllIdentifiers(enabledTypes, cancel)) {
                                        if (cancel.IsCancellationRequested) return Task.CompletedTask;

                                        if (!selectedMods.Contains(item.FormKey.ModKey)) continue;

                                        obs.OnNext(item);
                                    }
                                } catch (Exception ex) {
                                    obs.OnError(ex);
                                }
                                obs.OnCompleted();
                                return Task.CompletedTask;
                            });
                        });

                    return this.WhenAnyValue(x => x.InSearchMode)
                        .Select(inSearchMode => inSearchMode ? recordsInScope : Signal.Empty<IObservable<IMajorRecordIdentifierGetter>>())
                        .SwitchTo()
                        .ObserveOnTaskpool()
                        .Select(x => x.ToObservableChangeSet())
                        .SwitchTo()
                        .ObserveOnGui()
                        .Filter(this.WhenAnyValue(x => x.SearchMode)
                            .DistinctUntilChanged().CombineLatest(this.WhenAnyValue(x => x.LinkCache),
                                (searchMode, cache) => (SearchMode: searchMode, Cache: cache))
                            .Select(x => {
                                switch (x.SearchMode) {
                                    case FormKeyPickerSearchMode.None:
                                        return Signal.Return<Func<IMajorRecordIdentifierGetter, bool>>(_ => false);
                                    case FormKeyPickerSearchMode.EditorID:
                                        return this.WhenAnyValue(p => p.LinkCache).CombineLatest(
                                                this.WhenAnyValue(p => p.EditorID),
                                                this.WhenAnyValue(p => p.Filter),
                                                this.WhenAnyValue(p => p.NameSelector),
                                                (linkCache, editorId, filter, nameSelector)
                                                    => (LinkCache: linkCache,
                                                        EditorID: editorId,
                                                        Filter: filter,
                                                        NameSelector: nameSelector))
                                            .ThrottleMedium()
                                            .ObserveOnTaskpool()
                                            .Select(data => {
                                                return new Func<IMajorRecordIdentifierGetter, bool>(ident => {
                                                    if (data.Filter is not null && !data.Filter(ident.FormKey, ident.EditorID)) return false;

                                                    if (string.IsNullOrWhiteSpace(data.EditorID)) return true;

                                                    var editorID = data.NameSelector is null ? ident.EditorID : data.NameSelector(ident, data.LinkCache);
                                                    return !string.IsNullOrWhiteSpace(editorID) && editorID.Contains(data.EditorID, StringComparison.OrdinalIgnoreCase);
                                                });
                                            });
                                    case FormKeyPickerSearchMode.FormKey:
                                        return Signal.Return<Func<IMajorRecordIdentifierGetter, bool>>(_ => false);
                                    // todo update based on https://github.com/Mutagen-Modding/Mutagen/blob/dev/Mutagen.Bethesda.WPF/Plugins/AFormKeyPicker.cs
                                    // var modKeyToId = x.Cache?.ListedOrder
                                    //         .Select((mod, index) => (Mod: mod, Index: (byte) index))
                                    //         .Take(ModIndex.MaxIndex)
                                    //         .ToDictionary(t => t.Mod.ModKey, t => t.Index)
                                    //  ?? default;
                                    //
                                    // return formKeyStrChanged
                                    //     .ThrottleMedium()
                                    //     .ObserveOnTaskpool()
                                    //     .Select(rawStr => (RawStr: rawStr, FormKey: FormKey.TryFactory(rawStr), FormID: FormID.TryFactory(rawStr, false)))
                                    //     .Select<(string RawStr, FormKey? FormKey, FormID? ID), Func<IMajorRecordIdentifier, bool>>(term => ident => {
                                    //         var fk = ident.FormKey;
                                    //         if (fk == term.FormKey) return true;
                                    //         if (term.ID is null) return false;
                                    //
                                    //         if (term.RawStr.Length <= 6) return fk.ID == term.ID.Value.Raw;
                                    //         if (modKeyToId is null || !modKeyToId.TryGetValue(fk.ModKey, out var index)) return false;
                                    //
                                    //         var formID = new FormID(new ModIndex(index), fk.ID);
                                    //         return formID.Raw == term.ID.Value.Raw;
                                    //     });
                                    default:
                                        throw new InvalidOperationException();
                                }
                            })
                            .SwitchTo())
                        .Sort(RecordComparers.EditorIDComparer);
                },
                out var collectingRecords)
            .ToObservableCollection(x => new RecordNamePair(x, NameSelector(x, LinkCache)), ActivatedDisposable);

        collectingRecords
            .ObserveOnGui()
            .SubscribePrimitives(x => CollectingRecords = x)
            .DisposeWith(ActivatedDisposable);

        this.WhenAnyValue(x => x.FormLink)
            .SubscribePrimitives(x => {
                if (!x.FormKey.Equals(FormKey)) {
                    FormKey = FormLink.FormKey;
                }
            })
            .DisposeWith(ActivatedDisposable);

        this.WhenAnyValue(x => x.AllowsSearchMode)
            .Negate()
            .SubscribePrimitives(_ => InSearchMode = false)
            .DisposeWith(ActivatedDisposable);

        this.WhenAnyValue(x => x.InSearchMode)
            .Negate()
            .ObserveOnGui()
            .SubscribePrimitives(_ => ViewingAllowedTypes = false)
            .DisposeWith(ActivatedDisposable);
    }

    private void UpdateFormLink(FormKey formKey, ILinkCache? linkCache, ReadOnlyObservableCollection<TypeItem> types) {
        // Try to find a scoped type that can resolve the form key
        if (types is not null) {
            if (types is [{} firstType]) {
                FormLink = new FormLinkInformation(formKey, firstType.Type);
                return;
            }

            if (linkCache is not null) {
                foreach (var selectedType in types.Where(x => x.IsSelected).Select(x => x.Type)) {
                    if (!linkCache.TryResolve(formKey, selectedType, out var resolvedRecord)) continue;

                    FormLink = new FormLinkInformation(formKey, resolvedRecord.Registration.GetterType);
                    return;
                }
            }
        }

        // If no scoped type can resolve the form key, use major record type as fallback
        FormLink = new FormLinkInformation(formKey, typeof(IMajorRecordGetter));
    }

    private static readonly ConcurrentDictionary<Type, IEnumerable<Type>> InterfaceCache = new();

    private static IEnumerable<Type> GetMajorTypes(IEnumerable? types) {
        if (types is not IEnumerable<Type> scopedTypes || !scopedTypes.Any()) {
            return GetGetterTypes(GetSubclasses(IMajorRecordGetter.StaticRegistration.GetterType));
        }

        return scopedTypes
            .Select(type => {
                if (LoquiRegistration.TryGetRegister(type, out _)) return [type];
                if (InterfaceCache.TryGetValue(type, out var implementingTypes)) return implementingTypes;

                var list = GetGetterTypes(GetSubclasses(IMajorRecordGetter.StaticRegistration.GetterType))
                    .Where(t => TypeExt.InheritsFrom(t, type))
                    .ToArray();

                InterfaceCache.TryAdd(type, list);
                return list;
            })
            .SelectMany(x => x)
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase);

        IList<Type> GetGetterTypes(IEnumerable<Type> x) {
            return x.Select(type => LoquiRegistration.TryGetRegister(type, out var registration) ? registration.GetterType : null)
                .WhereNotNull()
                .Distinct()
                .OrderBy(type => type.Name)
                .ToList();
        }

        IEnumerable<Type> GetSubclasses(Type type) {
            return GetGetterTypes(AppDomain.CurrentDomain.GetAssemblies().SelectMany(s => s.GetTypes())
                .Where(p => type.IsAssignableFrom(p) && p.IsClass && p is { IsAbstract: false, IsInterface: false }));
        }
    }

    protected static IEnumerable<Type> EnabledTypes(IEnumerable<TypeItem> types) {
        return types.Where(x => x.IsSelected).Select(x => x.Type);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e) {
        base.OnApplyTemplate(e);

        var editorIdBox = e.NameScope.Find<TextBox>(EditorIDBoxName);
        AttachTextBox(editorIdBox, FormKeyPickerSearchMode.EditorID);
        var formKeyBox = e.NameScope.Find<TextBox>(FormKeyBoxName);
        AttachTextBox(formKeyBox, FormKeyPickerSearchMode.FormKey);
    }

    private void AttachTextBox(TextBox? textBox, FormKeyPickerSearchMode searchMode) {
        if (textBox is null) return;

        var textUpdated = textBox.WhenAnyValue(x => x.Text).Skip(1);
        textBox.WhenAnyValue(x => x.IsFocused)
            .Select(isFocused => isFocused ? textUpdated : Signal.Empty<string>())
            .SwitchTo()
            .Void()
            .SubscribePrimitives(_ => SearchMode = searchMode)
            .DisposeWith(TemplateDisposable);

        var pressed = new Signal<RxVoid>();
        textBox.RemoveHandler(PointerPressedEvent, PressHandler);
        textBox.AddDisposableHandler(PointerPressedEvent, PressHandler, handledEventsToo: true)
            .DisposeWith(TemplateDisposable);

        textBox.WhenAnyValue(x => x.IsFocused)
            .DistinctUntilChanged()
            .Where(focused => focused)
            .CombineLatest(pressed, (b, _) => b)
            .WithLatestFrom(
                this.WhenAnyValue(x => x.Found),
                (_, found) => found)
            .Where(found => !found)
            .SubscribePrimitives(_ => SearchMode = searchMode)
            .DisposeWith(TemplateDisposable);

        void PressHandler(object? o, PointerPressedEventArgs pointerPressedEventArgs) => pressed.OnNext(RxVoid.Default);
    }
}
