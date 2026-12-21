using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.Subrecord;
using CreationEditor.Skyrim.Avalonia.Services.Record.Editor;
using CreationEditor.Skyrim.Avalonia.Views.Record.Editor.Subrecord;
using FluentAvalonia.UI.Controls;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Xunit;
namespace CreationEditor.Skyrim.Avalonia.Tests.Views.Record.Editor.MajorRecord.Faction;

/// <summary>
/// Reproduces the vendor flag redo scenario: edits undone and redone while the vendor editor
/// controls are bound to the editable record. No edit besides the simulated ones may be recorded.
/// </summary>
public sealed class VendorRedoTests {
    private static (EditableFaction Editable, EditJournal Journal, List<string> Recorded) Create() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var faction = new Mutagen.Bethesda.Skyrim.Faction(mod) {
            EditorID = "TestFaction",
            Flags = Mutagen.Bethesda.Skyrim.Faction.FactionFlag.Vendor,
            Conditions = [new ConditionFloat { Data = new GetIsIDConditionData(), ComparisonValue = 1 }],
            VendorValues = new VendorValues {
                Radius = 0,
                StartHour = 0,
                EndHour = 0,
                OnlyBuysStolenItems = true,
                NotSellBuy = false,
            },
        };
        var editable = new EditableFaction(faction);
        var journal = new EditJournal();
        journal.Attach(editable);
        var recorded = new List<string>();
        editable.EditRecorded += edit => recorded.Add($"{edit.GetType().Name}:{edit.FieldId}");
        return (editable, journal, recorded);
    }

    private static Window CreateWindow(EditableFaction editable, ConditionCopyPasteController copyPaste) {
        var headerCheckBox = new CheckBox {
            [!ToggleButton.IsCheckedProperty] = new Binding(nameof(EditableFaction.Vendor)) {
                Source = editable,
                Mode = BindingMode.TwoWay,
            },
        };

        var panel = new StackPanel {
            [!InputElement.IsEnabledProperty] = new Binding(nameof(EditableFaction.Vendor)) {
                Source = editable,
            },
        };

        var numeric = new NumericUpDown {
            Minimum = 0, Maximum = 65535,
            [!NumericUpDown.ValueProperty] = new Binding("VendorValues.Radius") {
                Source = editable,
                Mode = BindingMode.TwoWay,
            },
        };

        var rangeSlider = new FARangeSlider {
            Minimum = 0,
            Maximum = 24,
            MinimumRange = 1,
            StepFrequency = 1,
            [!FARangeSlider.RangeStartProperty] = new Binding("VendorValues.StartHour") {
                Source = editable,
                Mode = BindingMode.TwoWay,
            },
            [!FARangeSlider.RangeEndProperty] = new Binding("VendorValues.EndHour") {
                Source = editable,
                Mode = BindingMode.TwoWay,
            },
        };

        var stolenCheckBox = new CheckBox {
            Content = "Only Buy Stolen Items",
            [!ToggleButton.IsCheckedProperty] = new Binding("VendorValues.OnlyBuysStolenItems") {
                Source = editable,
                Mode = BindingMode.TwoWay,
            },
        };

        var blacklistCheckBox = new CheckBox {
            Content = "Treat as Blacklist",
            [!ToggleButton.IsCheckedProperty] = new Binding("VendorValues.NotSellBuy") {
                Source = editable,
                Mode = BindingMode.TwoWay,
            },
        };

        var conditionsEditor = new ConditionsEditor {
            Conditions = editable.Conditions,
            CopyPasteController = copyPaste,
        };

        panel.Children.Add(numeric);
        panel.Children.Add(rangeSlider);
        panel.Children.Add(stolenCheckBox);
        panel.Children.Add(blacklistCheckBox);
        panel.Children.Add(conditionsEditor);

        var root = new StackPanel { Children = { headerCheckBox, panel } };
        var window = new Window {
            Width = 800,
            Height = 600,
            Content = root,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [AvaloniaFact]
    public void RedoUntilVendorUnchecked_RedoStackSurvives() {
        var (editable, journal, _) = Create();
        var window = CreateWindow(editable, new ConditionCopyPasteController());
        try {
            Dispatcher.UIThread.RunJobs();
            Assert.False(journal.CanUndo, "a spurious edit was recorded on realization");

            // Simulated user edits, vendor flag uncheck last
            editable.Conditions.Add(new EditableCondition(new ConditionFloat {
                Data = new GetIsIDConditionData(),
                ComparisonValue = 2,
            }));
            editable.VendorValues.Radius = 100;
            editable.Vendor = false;

            Assert.False(journal.CanRedo);
            Assert.False(editable.Vendor);

            // Undo everything
            journal.Undo();
            journal.Undo();
            journal.Undo();
            Assert.True(editable.Vendor);
            Assert.Single(editable.Conditions);

            // Redo everything, checking the redo stack survives each step
            journal.Redo();
            Assert.True(journal.CanRedo, "redo stack died after redoing the condition add");
            journal.Redo();
            Assert.True(journal.CanRedo, "redo stack died after redoing the radius edit");

            // Mimic the session feeding the analyzer: convert the local state on every journal change
            _ = editable.ToRecord();

            journal.Redo();
            Assert.False(journal.CanRedo);
            Assert.False(editable.Vendor);
            Assert.Equal(2, editable.Conditions.Count);
            Assert.Equal(100, editable.VendorValues.Radius);

            // A spurious entry would sit on top of the undo stack: undoing must revert the vendor flag
            journal.Undo();
            Assert.True(editable.Vendor, "a spurious journal entry was recorded, undo no longer reaches the vendor flag");
            Assert.Equal(100, editable.VendorValues.Radius);

            // Full cycle still works
            journal.Redo();
            Assert.False(editable.Vendor);
        } finally {
            window.Close();
        }
    }
}
