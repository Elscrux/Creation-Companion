using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.Subrecord;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using Xunit;
namespace CreationEditor.Skyrim.Avalonia.Tests.Models.Record.Editor.Subrecord;

public sealed class EditableConditionTests {
    private static (EditableFaction Faction, EditableCondition Condition) Create() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var faction = new Faction(mod) {
            EditorID = "TestFaction",
            Conditions = [
                new ConditionFloat {
                    Data = new GetIsIDConditionData(),
                    CompareOperator = CompareOperator.EqualTo,
                    ComparisonValue = 1,
                },
            ],
        };
        var editable = new EditableFaction(faction);
        return (editable, editable.Conditions[0]);
    }

    [Fact]
    public void ScalarEdit_BubblesToRecordJournal() {
        var (faction, condition) = Create();
        var journal = new EditJournal();
        journal.Attach(faction);

        // The session consumes Journal.Changed to update dirty state and the local record copy
        var changed = 0;
        using var changedSubscription = journal.Changed.SubscribePrimitives(_ => changed++);

        condition.CompareOperator = CompareOperator.NotEqualTo;

        Assert.True(journal.IsDirty);
        Assert.Equal(1, changed);

        journal.Undo();

        Assert.Equal(CompareOperator.EqualTo, condition.CompareOperator);
        Assert.False(journal.IsDirty);
        Assert.Equal(2, changed);

        journal.Redo();

        Assert.Equal(CompareOperator.NotEqualTo, condition.CompareOperator);
        Assert.Equal(3, changed);
    }

    [Fact]
    public void ScalarEdit_RaisesConditionsChanged() {
        var (faction, condition) = Create();
        var changed = new List<string?>();
        faction.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        condition.CompareOperator = CompareOperator.NotEqualTo;

        Assert.Contains("Conditions", changed);
    }

    [Fact]
    public void ScalarEdits_DifferentConditions_DoNotCoalesce() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var faction = new Faction(mod) {
            EditorID = "TestFaction",
            Conditions = [
                new ConditionFloat { Data = new GetIsIDConditionData(), ComparisonValue = 1 },
                new ConditionFloat { Data = new GetIsIDConditionData(), ComparisonValue = 2 },
            ],
        };
        var editable = new EditableFaction(faction);
        var journal = new EditJournal();
        journal.Attach(editable);

        editable.Conditions[0].CompareOperator = CompareOperator.NotEqualTo;
        editable.Conditions[1].CompareOperator = CompareOperator.GreaterThan;

        journal.Undo();

        Assert.Equal(CompareOperator.NotEqualTo, editable.Conditions[0].CompareOperator);
        Assert.Equal(CompareOperator.EqualTo, editable.Conditions[1].CompareOperator);
    }

    [Fact]
    public void FunctionEdit_ReplacesDataAndJournals() {
        var (faction, condition) = Create();
        var journal = new EditJournal();
        journal.Attach(faction);

        condition.Function = Condition.Function.GetStage;

        Assert.IsType<GetStageConditionData>(condition.Data);
        Assert.True(journal.IsDirty);

        journal.Undo();

        Assert.Equal(Condition.Function.GetIsID, condition.Function);
        Assert.IsType<GetIsIDConditionData>(condition.Data);
    }

    [Fact]
    public void DataChange_JournalsSnapshotAndUndoes() {
        var (faction, condition) = Create();
        var journal = new EditJournal();
        journal.Attach(faction);

        var channel = new Signal<RxVoid>();
        condition.DataChanged = channel;

        // The initial value of a new channel is not an edit
        channel.OnNext(RxVoid.Default);
        Assert.False(journal.IsDirty);

        var originalReference = condition.Data.Reference.FormKey;
        condition.Data.Reference = new FormLink<ISkyrimMajorRecordGetter>(FormKey.Factory("000123:TestMod.esp"));
        channel.OnNext(RxVoid.Default);

        Assert.True(journal.IsDirty);
        Assert.NotEqual(originalReference, condition.Data.Reference.FormKey);

        journal.Undo();

        Assert.Equal(originalReference, condition.Data.Reference.FormKey);
    }

    [Fact]
    public void DataChange_EmitsConditionsChanged() {
        var (faction, condition) = Create();
        var changed = new List<string?>();
        faction.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        var channel = new Signal<RxVoid>();
        condition.DataChanged = channel;
        channel.OnNext(RxVoid.Default);
        condition.Data.Reference = new FormLink<ISkyrimMajorRecordGetter>(FormKey.Factory("000123:TestMod.esp"));
        channel.OnNext(RxVoid.Default);

        Assert.Contains("Conditions", changed);
    }

    [Fact]
    public void AddCondition_UndoAndRedo_RestoresCondition() {
        var (faction, _) = Create();
        var journal = new EditJournal();
        journal.Attach(faction);

        faction.Conditions.Add(new EditableCondition());
        Assert.Equal(2, faction.Conditions.Count);
        Assert.True(journal.IsDirty);

        journal.Undo();
        Assert.Single(faction.Conditions);
        Assert.True(journal.CanRedo);

        journal.Redo();
        Assert.Equal(2, faction.Conditions.Count);

        journal.Undo();
        Assert.Single(faction.Conditions);
    }

    [Fact]
    public void ToCondition_AppliesConditionValues() {
        var (_, condition) = Create();
        condition.FloatValue = 42;
        condition.Or = true;

        var converted = condition.ToCondition();

        var conditionFloat = Assert.IsType<ConditionFloat>(converted);
        Assert.Equal(42, conditionFloat.ComparisonValue);
        Assert.True((converted.Flags & Condition.Flag.OR) != 0);
    }
}
