using System.Collections;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CreationEditor.Avalonia.Models.Mod;
using CreationEditor.Avalonia.Models.Selectables;
using CreationEditor.Services.Mutagen.Record;
using DynamicData.Binding;
using Loqui;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Noggog;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;
using Serilog;
namespace CreationEditor.Avalonia.Views.Record.Picker;

[TemplatePart(Name = EditorIDBoxName, Type = typeof(TextBox))]
[TemplatePart(Name = FormKeyBoxName, Type = typeof(TextBox))]
[TemplatePart(Name = PopupName, Type = typeof(Popup))]
public partial class AFormKeyPicker : ActivatableTemplatedControl {
    private const string EditorIDBoxName = "PART_EditorIDBox";
    private const string FormKeyBoxName = "PART_FormKeyBox";
    private const string PopupName = "PART_Popup";

    /// <summary>
    /// Upper bound of entries shown in the search popup.
    /// Keeps the per keystroke allocation bounded, users refine by typing instead of scrolling.
    /// </summary>
    private const int MaxPopupResults = 10000;

    public enum FormKeyPickerSearchMode {
        None,
        EditorID,
        FormKey,
    }

    private enum ChangeSource {
        None,
        External,
        UserEditorID,
        UserFormKeyStr,
        Internal,
    }

    private sealed record ScopeSnapshot(
        ILinkCache? LinkCache,
        IList<IMajorRecordGetter>? ScopedRecords,
        Type[] Types,
        Func<FormKey, string?, bool>? Filter);

    private sealed record ResolveRequest(int RequestId, ChangeSource Source, FormKey FormKey, string? EditorID, string? FormKeyStr, ScopeSnapshot Scope);

    private sealed record ResolveResult(int RequestId, ChangeSource Source, FormKey FormKey, string? EditorID, bool Found, Type? MatchedType);

    private sealed record PopupSnapshot(
        ILinkCache? LinkCache,
        IList<IMajorRecordGetter>? ScopedRecords,
        Type[] Types,
        IReadOnlySet<ModKey>? SelectedMods,
        Func<FormKey, string?, bool>? Filter,
        Func<IMajorRecordIdentifierGetter, ILinkCache?, string?> NameSelector,
        string SearchText,
        bool MatchFormKey);

    public static readonly Func<IMajorRecordIdentifierGetter, ILinkCache?, string?> DefaultNameSelector = static (record, _) => record.EditorID;

    #region Public API
    [GeneratedStyledProperty] public partial ILinkCache? LinkCache { get; set; }

    [GeneratedStyledProperty] public partial IEnumerable? ScopedTypes { get; set; }

    [GeneratedStyledProperty] public partial IList<IMajorRecordGetter>? ScopedRecords { get; set; }

    [GeneratedStyledProperty] public partial Func<FormKey, string?, bool>? Filter { get; set; }

    [GeneratedStyledProperty(DefaultValue = true)]
    public partial bool ShowFormKeyBox { get; set; }

    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial FormKey FormKey { get; set; }

    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial FormLinkInformation FormLink { get; set; }

    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial bool InSearchMode { get; set; }

    [GeneratedDirectProperty]
    public partial Func<IMajorRecordIdentifierGetter, ILinkCache?, string?> NameSelector { get; set; } = DefaultNameSelector;
    #endregion

    #region Template facing read only state
    [GeneratedDirectProperty(DefaultBindingMode = BindingMode.OneWayToSource)]
    public partial IObservable<FormKey> FormKeyChanged { get; set; }
    [GeneratedDirectProperty] public partial bool Found { get; private set; }
    [GeneratedDirectProperty] public partial ReadOnlyObservableCollection<TypeItem>? SelectableTypes { get; private set; }
    [GeneratedDirectProperty] public partial ReadOnlyObservableCollection<ModItem>? SelectableMods { get; private set; }
    [GeneratedDirectProperty] public partial bool AnyTypeSelected { get; private set; } = true;
    [GeneratedDirectProperty] public partial bool AnyModSelected { get; private set; } = true;
    [GeneratedDirectProperty] public partial IList? ApplicableEditorIDs { get; private set; }
    [GeneratedDirectProperty] public partial bool CollectingRecords { get; private set; }
    #endregion

    private readonly Signal<FormKey> _formKeyChanged = new();
    private readonly Signal<ResolveRequest> _resolveRequests = new();
    private readonly Signal<PopupSnapshot> _popupRefresh = new();

    /// <summary>
    /// Emission counters for pipeline performance gates, only written to, never read by production code.
    /// </summary>
    internal long ResolveRequestCount { get; private set; }
    internal long PopupRequestCount { get; private set; }

    private readonly ObservableCollectionExtended<RecordNamePair> _popupEntries = [];

    private ChangeSource _source;
    private bool _settingText;
    private int _requestId;
    private string? _lastTypeSelection;
    private string? _lastModSelection;

    private static readonly TimeSpan ResolveThrottle = TimeSpan.FromMilliseconds(100);

    private TextBox? _editorIdBox;
    private TextBox? _formKeyBox;
    private Popup? _popup;

    private IEnumerable? _allTypesSource;
    private Type[]? _allTypesCache;

    protected AFormKeyPicker() => FormKeyChanged = _formKeyChanged;

    private FormKeyPickerSearchMode SearchMode {
        get;
        set {
            if (field == value) return;

            field = value;
            InSearchMode = value is not FormKeyPickerSearchMode.None;
        }
    }

    private string PopupSearchText => SearchMode switch {
        FormKeyPickerSearchMode.EditorID => _editorIdBox?.Text ?? string.Empty,
        FormKeyPickerSearchMode.FormKey => _formKeyBox?.Text ?? string.Empty,
        _ => string.Empty,
    };

    [ReactiveCommand]
    public void Clear() {
        _source = ChangeSource.None;
        FormKey = FormKey.Null;
        SetText(_editorIdBox, string.Empty);
        SetText(_formKeyBox, string.Empty);
    }

    protected override void WhenActivated() {
        // Reset lazily built state, it is rebuilt on demand and its subscriptions died with the last activation
        SelectableTypes = null;
        SelectableMods = null;
        AnyTypeSelected = true;
        AnyModSelected = true;
        CollectingRecords = false;
        ApplicableEditorIDs = _popupEntries;

        // Resolve pipeline: one throttle point on the taskpool, resolution off the UI thread,
        // the apply stage marshals itself back to the UI thread
        _resolveRequests
            .Throttle(ResolveThrottle, RxSchedulers.TaskpoolScheduler)
            .Select(Resolve)
            .SubscribePrimitives(Apply)
            .DisposeWith(ActivatedDisposable);

        // Popup pipeline: only fed with snapshots while the popup is open, idle otherwise
        _popupRefresh
            .Throttle(ResolveThrottle, RxSchedulers.TaskpoolScheduler)
            .Select(BuildPopupEntries)
            .SubscribePrimitives(ApplyPopupEntries)
            .DisposeWith(ActivatedDisposable);

        // Output observable for consumers
        this.WhenAnyValue(x => x.FormKey)
            .DistinctUntilChanged()
            .SubscribePrimitives(formKey => _formKeyChanged.OnNext(formKey))
            .DisposeWith(ActivatedDisposable);

        // External form key changes trigger a resolve, internal ones are applied by Apply itself
        this.WhenAnyValue(x => x.FormKey)
            .DistinctUntilChanged()
            .SubscribePrimitives(_ => {
                if (_source is ChangeSource.Internal) return;

                RequestResolve(ChangeSource.External);
            })
            .DisposeWith(ActivatedDisposable);

        // FormLink mirrors FormKey
        this.WhenAnyValue(x => x.FormLink)
            .SubscribePrimitives(formLink => {
                if (_source is ChangeSource.Internal || formLink is null) return;

                if (!formLink.FormKey.Equals(FormKey)) FormKey = formLink.FormKey;
            })
            .DisposeWith(ActivatedDisposable);

        // Scope changes re-resolve the current form key, the initial emission resolves the initial value
        this.WhenAnyValue(
                x => x.LinkCache,
                x => x.ScopedTypes,
                x => x.ScopedRecords,
                x => x.Filter)
            .DistinctUntilChanged()
            .SubscribePrimitives(_ => RequestResolve(ChangeSource.External))
            .DisposeWith(ActivatedDisposable);

        // Popup lifecycle
        this.WhenAnyValue(x => x.InSearchMode)
            .DistinctUntilChanged()
            .SubscribePrimitives(inSearchMode => {
                if (inSearchMode) {
                    FillSelectionLists();
                    RequestPopupRefresh();
                } else {
                    SearchMode = FormKeyPickerSearchMode.None;
                }
            })
            .DisposeWith(ActivatedDisposable);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e) {
        base.OnApplyTemplate(e);

        TemplateDisposable.Clear();
        _editorIdBox = e.NameScope.Find<TextBox>(EditorIDBoxName);
        _formKeyBox = e.NameScope.Find<TextBox>(FormKeyBoxName);
        _popup = e.NameScope.Find<Popup>(PopupName);

        AttachTextBox(_editorIdBox, FormKeyPickerSearchMode.EditorID);
        AttachTextBox(_formKeyBox, FormKeyPickerSearchMode.FormKey);

        // Populate the boxes with the current state, the resolve pipeline might have run before the template was applied
        RequestResolve(ChangeSource.External);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        base.OnPointerReleased(e);

        if (e is not { Handled: false, Source: Visual source }) return;
        if (_popup?.IsInsidePopup(source) is not true) return;

        var border = source.FindAncestorOfType<Border>(true);
        if (border?.DataContext is not RecordNamePair pair) return;

        _source = ChangeSource.None;
        FormKey = pair.Record.FormKey;
        InSearchMode = false;
    }

    private void AttachTextBox(TextBox? textBox, FormKeyPickerSearchMode searchMode) {
        if (textBox is null) return;

        textBox.WhenAnyValue(x => x.Text)
            .Skip(1)
            .SubscribePrimitives(_ => {
                if (_settingText) return;

                SearchMode = searchMode;
                RequestResolve(searchMode is FormKeyPickerSearchMode.EditorID
                    ? ChangeSource.UserEditorID
                    : ChangeSource.UserFormKeyStr);
                RequestPopupRefresh();
            })
            .DisposeWith(TemplateDisposable);

        textBox.AddDisposableHandler(PointerPressedEvent, PressHandler, handledEventsToo: true)
            .DisposeWith(TemplateDisposable);
        void PressHandler(object? sender, PointerPressedEventArgs e) {
            if (Found) return;

            SearchMode = searchMode;
        }
    }

    private void SetText(TextBox? textBox, string? text) {
        if (textBox is null || textBox.Text == text) return;

        _settingText = true;
        try {
            textBox.Text = text;
        } finally {
            _settingText = false;
        }
    }

    #region Resolve
    private void RequestResolve(ChangeSource source) {
        ResolveRequestCount++;
        _resolveRequests.OnNext(new ResolveRequest(
            ++_requestId,
            source,
            FormKey,
            _editorIdBox?.Text,
            _formKeyBox?.Text,
            new ScopeSnapshot(LinkCache, ScopedRecords, GetEnabledTypes(), Filter)));
    }

    private static ResolveResult Resolve(ResolveRequest request) {
        try {
            return request.Source switch {
                ChangeSource.UserEditorID => ResolveByEditorID(request.RequestId, request.EditorID, request.Scope),
                ChangeSource.UserFormKeyStr => ResolveByFormKeyStr(request.RequestId, request.FormKeyStr, request.Scope),
                _ => ResolveByFormKey(request.RequestId, request.Source, request.FormKey, request.Scope),
            };
        } catch (Exception ex) {
            Log.Error(ex, "FormKeyPicker resolve failed for {Source}", request.Source);
            return new ResolveResult(request.RequestId, request.Source, FormKey.Null, null, false, null);
        }
    }

    private static ResolveResult ResolveByFormKey(int requestId, ChangeSource source, FormKey formKey, ScopeSnapshot scope) {
        if (formKey.IsNull) {
            return new ResolveResult(requestId, source, FormKey.Null, null, false, null);
        }

        var (editorId, matchedType) = ResolveEditorID(formKey, scope);
        return new ResolveResult(requestId, source, formKey, editorId, editorId is not null, matchedType);
    }

    private static ResolveResult ResolveByEditorID(int requestId, string? editorId, ScopeSnapshot scope) {
        if (scope.LinkCache is null || editorId.IsNullOrWhiteSpace()) {
            return new ResolveResult(requestId, ChangeSource.UserEditorID, FormKey.Null, null, false, null);
        }

        FormKey formKey;
        Type? matchedType = null;
        if (scope.ScopedRecords is not null) {
            var record = scope.ScopedRecords.FirstOrDefault(r => string.Equals(r.EditorID, editorId, StringComparison.Ordinal));
            if (record is null) {
                return new ResolveResult(requestId, ChangeSource.UserEditorID, FormKey.Null, null, false, null);
            }
            formKey = record.FormKey;
            matchedType = record.Type;
        } else if (!scope.LinkCache.TryResolveIdentifier(editorId, scope.Types, out formKey)) {
            return new ResolveResult(requestId, ChangeSource.UserEditorID, FormKey.Null, null, false, null);
        }

        var filter = scope.Filter;
        if (filter is not null && !filter(formKey, editorId)) {
            return new ResolveResult(requestId, ChangeSource.UserEditorID, FormKey.Null, null, false, null);
        }

        return new ResolveResult(requestId, ChangeSource.UserEditorID, formKey, editorId, true, matchedType);
    }

    private static ResolveResult ResolveByFormKeyStr(int requestId, string? raw, ScopeSnapshot scope) {
        if (raw.IsNullOrWhiteSpace() || !FormKey.TryFactory(raw.Trim(), out var formKey)) {
            return new ResolveResult(requestId, ChangeSource.UserFormKeyStr, FormKey.Null, null, false, null);
        }

        // A well-formed form key is accepted even when it cannot be resolved to a record
        var (editorId, matchedType) = ResolveEditorID(formKey, scope);
        var filter = scope.Filter;
        if (filter is not null && !filter(formKey, editorId)) {
            return new ResolveResult(requestId, ChangeSource.UserFormKeyStr, FormKey.Null, null, false, null);
        }

        return new ResolveResult(requestId, ChangeSource.UserFormKeyStr, formKey, editorId, editorId is not null, matchedType);
    }

    private static (string? EditorID, Type? MatchedType) ResolveEditorID(FormKey formKey, ScopeSnapshot scope) {
        if (scope.ScopedRecords is not null) {
            var record = scope.ScopedRecords.FirstOrDefault(r => r.FormKey == formKey);
            return (record?.EditorID, record?.Type);
        }

        if (scope.LinkCache is null) return (null, null);
        if (!scope.LinkCache.TryResolveIdentifier(formKey, scope.Types, out var editorId, out var matchedType)) return (null, null);

        return (editorId, matchedType);
    }

    private void Apply(ResolveResult result) {
        // Resolution ran on a taskpool thread, the result is applied on the UI thread
        if (!Dispatcher.UIThread.CheckAccess()) {
            Dispatcher.UIThread.Post(() => Apply(result));
            return;
        }

        // A newer request was issued while this one was in flight, its result is outdated
        if (result.RequestId != _requestId) return;

        _source = ChangeSource.Internal;
        try {
            // The form key is the source of truth for external resolves, only user text input may change it
            if (result.Source is ChangeSource.UserEditorID or ChangeSource.UserFormKeyStr
             && !result.FormKey.Equals(FormKey)) {
                FormKey = result.FormKey;
            }
            if (Found != result.Found) Found = result.Found;

            var formKeyStr = result.FormKey.IsNull ? string.Empty : result.FormKey.ToString();
            if (result.Source is not ChangeSource.UserFormKeyStr) SetText(_formKeyBox, formKeyStr);
            if (result.Source is not ChangeSource.UserEditorID) SetText(_editorIdBox, result.EditorID ?? string.Empty);

            UpdateFormLink(result);
        } finally {
            _source = ChangeSource.None;
        }
    }

    private void UpdateFormLink(ResolveResult result) {
        if (result.MatchedType is not null) {
            FormLink = new FormLinkInformation(result.FormKey, result.MatchedType);
            return;
        }

        if (result.FormKey.IsNull) {
            FormLink = new FormLinkInformation(result.FormKey, typeof(IMajorRecordGetter));
            return;
        }

        if (LinkCache is not null && LinkCache.TryResolveIdentifier(result.FormKey, GetEnabledTypes(), out _, out var matchedType)) {
            FormLink = new FormLinkInformation(result.FormKey, matchedType);
            return;
        }

        FormLink = new FormLinkInformation(result.FormKey, typeof(IMajorRecordGetter));
    }
    #endregion

    #region Popup
    private void RequestPopupRefresh() {
        if (!InSearchMode) return;

        PopupRequestCount++;
        CollectingRecords = true;
        _popupRefresh.OnNext(new PopupSnapshot(
            LinkCache,
            ScopedRecords,
            GetEnabledTypes(),
            GetSelectedMods(),
            Filter,
            NameSelector,
            PopupSearchText.Trim(),
            SearchMode is FormKeyPickerSearchMode.FormKey));
    }

    private static List<RecordNamePair> BuildPopupEntries(PopupSnapshot snapshot) {
        if (snapshot.LinkCache is null || snapshot.Types.Length == 0) return [];

        IEnumerable<IMajorRecordIdentifierGetter> source;
        var scopedRecords = snapshot.ScopedRecords;
        if (scopedRecords is not null) {
            source = scopedRecords.Where(r => r.Type.InheritsFromAny(snapshot.Types));
        } else {
            source = FormKeyLookupCache.GetIdentifiers(snapshot.LinkCache, snapshot.Types);
            if (snapshot.SelectedMods is not null) {
                source = source.Where(r => snapshot.SelectedMods.Contains(r.FormKey.ModKey));
            }
        }

        var filter = snapshot.Filter;
        var nameSelector = snapshot.NameSelector;
        var useDefaultSelector = ReferenceEquals(nameSelector, DefaultNameSelector);
        var searchText = snapshot.SearchText;

        var result = new List<RecordNamePair>();
        foreach (var ident in source) {
            if (filter is not null && !filter(ident.FormKey, ident.EditorID)) continue;

            var name = useDefaultSelector ? ident.EditorID : nameSelector(ident, snapshot.LinkCache);
            if (searchText.Length > 0) {
                var matchTarget = snapshot.MatchFormKey ? ident.FormKey.ToString() : name;
                if (matchTarget is null || !matchTarget.Contains(searchText, StringComparison.OrdinalIgnoreCase)) continue;
            }

            result.Add(new RecordNamePair(ident, name));
            if (result.Count >= MaxPopupResults) break;
        }

        if (scopedRecords is not null) {
            result.Sort(static (x, y) => string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase));
        }
        return result;
    }

    private void ApplyPopupEntries(List<RecordNamePair> entries) {
        if (!Dispatcher.UIThread.CheckAccess()) {
            Dispatcher.UIThread.Post(() => ApplyPopupEntries(entries));
            return;
        }

        CollectingRecords = false;
        _popupEntries.ReplaceWith(entries);
    }

    private IReadOnlySet<ModKey>? GetSelectedMods() {
        var selectableMods = SelectableMods;
        if (selectableMods is null) return null;

        var selected = selectableMods.Where(m => m.IsSelected).Select(m => m.ModKey).ToHashSet();
        return selected.Count == selectableMods.Count ? null : selected;
    }

    private void FillSelectionLists() {
        if (SelectableTypes is null) {
            var types = GetMajorTypes(ScopedTypes)
                .Select(t => new TypeItem { Type = t, IsSelected = true });
            SelectableTypes = new ReadOnlyObservableCollection<TypeItem>(new ObservableCollectionExtended<TypeItem>(types));
            AnyTypeSelected = true;
            _lastTypeSelection = ComputeTypeSelection();

            // The selection change set emits once per item on subscribe, throttle the burst into one update
            SelectableTypes.SelectionChanged()
                .Throttle(ResolveThrottle, RxSchedulers.TaskpoolScheduler)
                .SubscribePrimitives(_ => Dispatcher.UIThread.Post(OnSelectionChanged))
                .DisposeWith(ActivatedDisposable);
        }

        if (SelectableMods is null) {
            var linkCache = LinkCache;
            if (linkCache is null) return;

            var mods = linkCache.ListedOrder.Select(m => new ModItem(m.ModKey) { IsSelected = true });
            SelectableMods = new ReadOnlyObservableCollection<ModItem>(new ObservableCollectionExtended<ModItem>(mods));
            AnyModSelected = true;
            _lastModSelection = ComputeModSelection();

            SelectableMods.SelectionChanged()
                .Throttle(ResolveThrottle, RxSchedulers.TaskpoolScheduler)
                .SubscribePrimitives(_ => Dispatcher.UIThread.Post(OnSelectionChanged))
                .DisposeWith(ActivatedDisposable);
        }
    }

    private void OnSelectionChanged() {
        var typeSelection = ComputeTypeSelection();
        var modSelection = ComputeModSelection();
        if (typeSelection == _lastTypeSelection && modSelection == _lastModSelection) return;

        _lastTypeSelection = typeSelection;
        _lastModSelection = modSelection;

        AnyTypeSelected = SelectableTypes is not null && SelectableTypes.Any(t => t.IsSelected);
        AnyModSelected = SelectableMods is null || SelectableMods.Any(m => m.IsSelected);
        RequestResolve(ChangeSource.External);
        RequestPopupRefresh();
    }

    private string? ComputeTypeSelection() {
        return SelectableTypes is null ? null : string.Join("|", SelectableTypes.Where(t => t.IsSelected).Select(t => t.Type.FullName));
    }

    private string? ComputeModSelection() {
        return SelectableMods is null ? null : string.Join("|", SelectableMods.Where(m => m.IsSelected).Select(m => m.ModKey));
    }
    #endregion

    #region Types
    protected Type[] GetEnabledTypes() {
        var selectableTypes = SelectableTypes;
        if (selectableTypes is not null) {
            return selectableTypes.Where(x => x.IsSelected).Select(x => x.Type).ToArray();
        }

        if (_allTypesCache is null || !ReferenceEquals(_allTypesSource, ScopedTypes)) {
            _allTypesSource = ScopedTypes;
            _allTypesCache = GetMajorTypes(ScopedTypes).ToArray();
        }
        return _allTypesCache;
    }

    private static readonly ConditionalWeakTable<object, Type[]> ScopedTypesCache = new();
    private static Type[]? _allMajorTypesCache;

    private static IReadOnlyList<Type> GetMajorTypes(IEnumerable? types) {
        if (types is not IEnumerable<Type> scopedTypes || !scopedTypes.Any()) {
            return _allMajorTypesCache ??= GetGetterTypes(GetSubclasses(IMajorRecordGetter.StaticRegistration.GetterType)).ToArray();
        }

        return ScopedTypesCache.GetValue(types, static t => ComputeMajorTypes((IEnumerable<Type>) t));

        static Type[] ComputeMajorTypes(IEnumerable<Type> scopedTypes) {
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
                .Distinct()
                .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
    }

    private static readonly ConcurrentDictionary<Type, IEnumerable<Type>> InterfaceCache = new();

    private static IList<Type> GetGetterTypes(IEnumerable<Type> x) {
        return x.Select(type => LoquiRegistration.TryGetRegister(type, out var registration) ? registration.GetterType : null)
            .WhereNotNull()
            .Distinct()
            .OrderBy(type => type.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IEnumerable<Type> GetSubclasses(Type type) {
        return GetGetterTypes(AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(GetAssemblyTypes)
            .Where(p => type.IsAssignableFrom(p) && p.IsClass && p is { IsAbstract: false, IsInterface: false }));
    }

    private static IEnumerable<Type> GetAssemblyTypes(Assembly assembly) {
        try {
            return assembly.GetTypes();
        } catch (ReflectionTypeLoadException ex) {
            return ex.Types.WhereNotNull();
        }
    }
    #endregion
}
