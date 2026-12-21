using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;
using CreationEditor.Skyrim.Avalonia.Views.Record.Picker;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Xunit;
namespace CreationEditor.Skyrim.Avalonia.Tests.Views.Record.Picker;

public sealed class TargetPickerTests {
    [AvaloniaFact]
    public void Activation_DoesNotOverwriteBoundTarget() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var cellKey = new FormKey(mod.ModKey, 0x800);
        var faction = new Faction(mod) {
            EditorID = "TestFaction",
            Flags = Faction.FactionFlag.Vendor,
            VendorLocation = new LocationTargetRadius {
                Target = new LocationCell { Link = new FormLink<ICellGetter>(cellKey) },
            },
        };
        var editable = new EditableFaction(faction);
        var journal = new EditJournal();
        journal.Attach(editable);
        var recorded = new List<string>();
        editable.EditRecorded += edit => recorded.Add($"{edit.GetType().Name}:{edit.FieldId}");

        var targetPicker = new TargetPicker();
        targetPicker[!TargetPicker.TargetProperty] = new Binding("VendorLocation.Target") {
            Source = editable,
            Mode = BindingMode.TwoWay,
        };
        targetPicker.LinkCache = new[] { (ISkyrimModGetter) mod }.ToImmutableLinkCache();

        var window = new Window { Content = targetPicker };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var target = Assert.IsType<LocationCell>(editable.VendorLocation.Target);
        Assert.Equal(cellKey, target.Link.FormKey);
        Assert.True(recorded.Count == 0, $"spurious edits on activation: {string.Join(", ", recorded)}");
    }
}
