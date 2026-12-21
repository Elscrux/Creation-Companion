using System.Reflection;
using CreationEditor.Avalonia.Models.Record.Editor;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Skyrim.Avalonia.Models.Record.Editor.Subrecord;

[IReactiveObject]
public sealed partial class EditableCondition : IRecordEditSource {
    public enum ExtendedRunOnType {
        Subject,
        Target,
        Reference,
        CombatTarget,
        LinkedReference,
        QuestAlias,
        PackageData,
        EventData,
        Player,
    }

    private static readonly PropertyInfo? FunctionProperty = typeof(IConditionDataGetter).GetProperty(nameof(IConditionDataGetter.Function));

    private readonly MultipleDisposable _disposable = new();
    private readonly bool _isInitializing;

    /// <summary>
    /// State of the condition data before the currently recorded edit burst, so data edits journal
    /// snapshot entries against the last saved off state.
    /// </summary>
    private ConditionData _dataBaseline = new GetIsIDConditionData();

    public event Action<IRecordEdit>? EditRecorded;

    [GenerateJournalingProperty] public partial ExtendedRunOnType RunOnType { get; set; }
    [GenerateJournalingProperty] public partial FormLink<IPlacedGetter> ReferenceLink { get; set; }

    [GenerateJournalingProperty] public partial Condition.Function Function { get; set; }
    public ConditionData Data {
        get;
        set {
            field = value;
            // The data was replaced as a whole, e.g. by a function change or an undo replay, so
            // subsequent data edits journal snapshots against the new state. The replacement itself
            // is not journaled here: a function change is journaled as a Function edit and undo
            // replays are already suppressed.
            _dataBaseline = value.DeepCopy();
            this.RaisePropertyChanged();
        }
    }
    [Reactive] public partial IObservable<RxVoid>? DataChanged { get; set; }

    [GenerateJournalingProperty] public partial CompareOperator CompareOperator { get; set; }

    [GenerateJournalingProperty] public partial FormKey GlobalValue { get; set; }
    [GenerateJournalingProperty] public partial float FloatValue { get; set; }

    [GenerateJournalingProperty] public partial bool UseGlobal { get; set; }

    [GenerateJournalingProperty] public partial bool Or { get; set; }
    [GenerateJournalingProperty] public partial bool SwapSubjectAndTarget { get; set; }

    [GenerateJournalingProperty] public partial int QuestAlias { get; set; }
    [GenerateJournalingProperty] public partial sbyte PackageData { get; set; }
    [GenerateJournalingProperty] public partial Enum? EventData { get; set; }

    public IObservable<bool>? ShowMoreRunOn { get; }
    public IObservable<bool>? ShowReference { get; }
    public IObservable<bool>? ShowQuestAlias { get; }
    public IObservable<bool>? ShowPackageData { get; }
    public IObservable<bool>? ShowEventData { get; }

    public EditableCondition() {
        _isInitializing = true;
        ReferenceLink = new FormLink<IPlacedGetter>();
        Data = new GetIsIDConditionData();
        Function = Condition.Function.GetIsID;
        RunOnType = ExtendedRunOnType.Subject;

        var runOnTypeChanged = this.WhenAnyValueUnsafe(x => x.RunOnType);

        ShowReference = runOnTypeChanged
            .Select(runOnType => runOnType == ExtendedRunOnType.Reference);

        ShowQuestAlias = runOnTypeChanged
            .Select(runOnType => runOnType == ExtendedRunOnType.QuestAlias);

        ShowPackageData = runOnTypeChanged
            .Select(runOnType => runOnType == ExtendedRunOnType.PackageData);

        ShowEventData = runOnTypeChanged
            .Select(runOnType => runOnType == ExtendedRunOnType.EventData);

        ShowMoreRunOn = ShowReference.CombineLatest(
                ShowQuestAlias,
                ShowPackageData,
                ShowEventData)
            .Select(x => x.First || x.Second || x.Third || x.Fourth);

        // Update condition data when the function changes
        this.WhenAnyValueUnsafe(x => x.Function)
            .DistinctUntilChanged()
            .SubscribePrimitives(function => Data = function.ToCondition())
            .DisposeWith(_disposable);

        // Set the reference to the player when RunOnType is player
        this.WhenAnyValueUnsafe(x => x.RunOnType)
            .DistinctUntilChanged()
            .SubscribePrimitives(runOnType => {
                if (runOnType == ExtendedRunOnType.Player) {
                    ReferenceLink.SetTo(Mutagen.Bethesda.FormKeys.SkyrimSE.Skyrim.PlayerRef.FormKey);
                }
            })
            .DisposeWith(_disposable);

        // Journal data parameter edits as snapshots of the whole condition data.
        // Every channel starts with the current value, which is not an edit, so it is skipped.
        this.WhenAnyValueUnsafe(x => x.DataChanged)
            .Where(channel => channel is not null)
            .Select(channel => channel!.Skip(1))
            .SwitchTo()
            .SubscribePrimitives(_ => JournalDataEdit())
            .DisposeWith(_disposable);

        _isInitializing = false;
    }

    public EditableCondition(IConditionGetter parent) : this() {
        _isInitializing = true;
        var value = FunctionProperty?.GetValue(parent.Data);
        if (value is Condition.Function function) Function = function;

        switch (parent) {
            case IConditionFloat conditionFloat:
                UseGlobal = false;
                FloatValue = conditionFloat.ComparisonValue;
                break;
            case IConditionGlobal conditionGlobal:
                UseGlobal = true;
                GlobalValue = conditionGlobal.ComparisonValue.FormKey;
                break;
        }

        Data = parent.Data.DeepCopy();
        ReferenceLink = new FormLink<IPlacedGetter>(Data.Reference.FormKey);

        if (Data.Reference.FormKey == Mutagen.Bethesda.FormKeys.SkyrimSE.Skyrim.PlayerRef.FormKey
         && Data.RunOnType == Condition.RunOnType.Reference) {
            RunOnType = ExtendedRunOnType.Player;
        } else {
            RunOnType = (ExtendedRunOnType) Data.RunOnType;
        }

        CompareOperator = parent.CompareOperator;

        Or = (parent.Flags & Condition.Flag.OR) != 0;
        SwapSubjectAndTarget = (parent.Flags & Condition.Flag.SwapSubjectAndTarget) != 0;

        switch (Data.RunOnType) {
            case Condition.RunOnType.QuestAlias:
                QuestAlias = Data.RunOnTypeIndex;
                break;
            case Condition.RunOnType.PackageData:
                PackageData = (sbyte) Data.RunOnTypeIndex;
                break;
            case Condition.RunOnType.EventData:
                EventData = (GetEventDataConditionData.EventMember) Data.RunOnTypeIndex;
                break;
        }

        _isInitializing = false;
    }

    private void OnEditablePropertyChanged<T>(string fieldId, T oldValue, T newValue, Action<T> apply) {
        if (Equals(oldValue, newValue)) return;

        if (!_isInitializing) {
            EditRecorded?.Invoke(new FieldRecordEdit<T>(fieldId, oldValue, newValue, apply));
        }
        this.RaisePropertyChanged(fieldId);
    }

    /// <summary>
    /// Journals a snapshot edit of the condition data, so parameter edits made through the reflection
    /// bound data controls are recorded and reversible. The journal coalesces rapid successive edits.
    /// </summary>
    private void JournalDataEdit() {
        if (_isInitializing) return;

        var newValue = Data.DeepCopy();
        if (DataSnapshotEquals(_dataBaseline, newValue)) return;

        EditRecorded?.Invoke(new FieldRecordEdit<ConditionData>("Data", _dataBaseline, newValue, v => Data = v));
        _dataBaseline = newValue;
    }

    /// <summary>
    /// Realizing the data controls emits their initial bound values, which must not be journaled as
    /// an edit, so a snapshot is only recorded when it actually differs from the last recorded state.
    /// </summary>
    private static bool DataSnapshotEquals(ConditionData left, ConditionData right) {
        if (left.GetType() != right.GetType()) return false;

        foreach (var property in left.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)) {
            if (!property.CanRead) continue;
            if (!Equals(property.GetValue(left), property.GetValue(right))) return false;
        }

        return true;
    }

    public Condition ToCondition() {
        Condition condition = UseGlobal
            ? new ConditionGlobal { ComparisonValue = new FormLink<IGlobalGetter>(GlobalValue) }
            : new ConditionFloat { ComparisonValue = FloatValue };

        condition.Data = Data;
        condition.Data.RunOnType = RunOnType == ExtendedRunOnType.Player
            ? Condition.RunOnType.Reference
            : (Condition.RunOnType) RunOnType;
        condition.Data.Reference = new FormLink<ISkyrimMajorRecordGetter>(ReferenceLink.FormKey);

        if (Or) condition.Flags |= Condition.Flag.OR;
        if (SwapSubjectAndTarget) condition.Flags |= Condition.Flag.SwapSubjectAndTarget;

        condition.CompareOperator = CompareOperator;

        condition.Data.RunOnTypeIndex = RunOnType switch {
            ExtendedRunOnType.QuestAlias => QuestAlias,
            ExtendedRunOnType.PackageData => PackageData,
            ExtendedRunOnType.EventData => Convert.ToInt32(EventData),
            _ => -1,
        };

        return condition;
    }

    private static readonly List<string> BannedProperties = [
        "StaticRegistration",
        "RunOnType",
        "Reference",
        "Unknown3",
        "UseAliases",
        "UsePackageData",
    ];

    public static IEnumerable<PropertyInfo> GetParameterProperties(ConditionData data) {
        return data
            .GetType()
            .GetProperties()
            .Where(propertyInfo => {
                if (propertyInfo.Name.Contains("Unused")) return false;

                return !BannedProperties.Contains(propertyInfo.Name);
            });
    }
}
