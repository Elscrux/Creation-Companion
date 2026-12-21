using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Themes.Fluent2;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.Subrecord;
using CreationEditor.Skyrim.Avalonia.Views.Record.Editor.Subrecord;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Xunit;
namespace CreationEditor.Skyrim.Avalonia.Tests.Views.Record.Editor.Subrecord;

public sealed class ConditionValueTests {
    private static (EditableFaction Faction, EditableCondition Condition, EditJournal Journal) Create() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var faction = new Faction(mod) {
            EditorID = "TestFaction",
            Conditions = [new ConditionFloat { Data = new GetIsIDConditionData(), ComparisonValue = 1 }],
        };
        var editable = new EditableFaction(faction);
        var journal = new EditJournal();
        journal.Attach(editable);
        return (editable, editable.Conditions[0], journal);
    }

    [AvaloniaFact]
    public void NumericValue_RestoresVisuallyOnUndo() {
        var (faction, condition, journal) = Create();
        var conditionValue = new ConditionValue {
            Condition = condition,
        };

        var window = new Window {
            Content = conditionValue,
            Styles = { new Fluent2Theme() },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var numeric = conditionValue.GetVisualDescendants().OfType<NumericUpDown>().Single();
        Assert.Equal(1, numeric.Value);

        condition.FloatValue = 42;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(42, numeric.Value);

        journal.Undo();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, condition.FloatValue);
        Assert.Equal(1, numeric.Value);
    }
}
