using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent2;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CreationEditor.Avalonia.Views.Record.Picker;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Xunit;
namespace CreationEditor.Skyrim.Avalonia.Tests.Views.Record.Picker;

/// <summary>
/// Performance gates for the resolve and popup pipelines, measured via the internal emission counters.
/// </summary>
public sealed class FormKeyPickerPipelineGateTests {
    private static (SkyrimMod Mod, ILinkCache LinkCache) CreateEnvironment() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var npc = new Npc(mod) { EditorID = "TestNpc" };
        mod.Npcs.Add(npc);
        var armor = new Armor(mod) { EditorID = "TestArmor" };
        mod.Armors.Add(armor);
        return (mod, new[] { (ISkyrimModGetter) mod }.ToImmutableLinkCache());
    }

    private static Window CreateWindow(StackPanel content) {
        var window = new Window();
        window.Styles.Add(new Fluent2Theme());
        window.Styles.Add(new StyleInclude(new Uri("avares://CreationEditor.Avalonia")) {
            Source = new Uri("avares://CreationEditor.Avalonia/Views/Record/Picker/FormKeyPicker.axaml"),
        });
        window.Content = content;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static void PumpUntil(Func<bool> condition, TimeSpan? timeout = null) {
        var stopwatch = Stopwatch.StartNew();
        var limit = timeout ?? TimeSpan.FromSeconds(5);
        while (!condition()) {
            if (stopwatch.Elapsed > limit) throw new TimeoutException("Condition was not met in time");

            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(10);
        }
    }

    private static void Settle(TimeSpan duration) {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < duration) {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(10);
        }
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void IdlePickers_ProduceZeroEmissions() {
        var (_, linkCache) = CreateEnvironment();
        var stackPanel = new StackPanel();
        var pickers = new List<FormKeyPicker>();
        for (var i = 0; i < 50; i++) {
            var picker = new FormKeyPicker { LinkCache = linkCache };
            stackPanel.Children.Add(picker);
            pickers.Add(picker);
        }
        var window = CreateWindow(stackPanel);

        // Let the initial activation resolves settle
        PumpUntil(() => pickers.All(p => p.ResolveRequestCount > 0));
        Settle(TimeSpan.FromMilliseconds(300));

        var resolveCount = pickers.Sum(p => p.ResolveRequestCount);
        var popupCount = pickers.Sum(p => p.PopupRequestCount);

        Settle(TimeSpan.FromMilliseconds(300));

        Assert.Equal(resolveCount, pickers.Sum(p => p.ResolveRequestCount));
        Assert.Equal(popupCount, pickers.Sum(p => p.PopupRequestCount));
        Assert.Equal(0, popupCount);
        window.Close();
    }

    [AvaloniaFact]
    public void Typing_TriggersSingleResolvePerThrottleWindow() {
        var (_, linkCache) = CreateEnvironment();
        var picker = new FormKeyPicker { LinkCache = linkCache };
        var window = CreateWindow(new StackPanel { Children = { picker } });

        PumpUntil(() => picker.ResolveRequestCount > 0);
        Settle(TimeSpan.FromMilliseconds(200));
        var before = picker.ResolveRequestCount;

        var editorIdBox = picker.GetVisualDescendants().OfType<TextBox>().First(x => x.Name == "PART_EditorIDBox");
        editorIdBox.Text = "TestNpc";

        PumpUntil(() => picker.Found);
        Settle(TimeSpan.FromMilliseconds(200));

        Assert.Equal(before + 1, picker.ResolveRequestCount);
        window.Close();
    }

    [AvaloniaFact]
    public void PopupClosed_ScopeChangesProduceNoPopupWork() {
        var (_, linkCache) = CreateEnvironment();
        var picker = new FormKeyPicker { LinkCache = linkCache };
        var window = CreateWindow(new StackPanel { Children = { picker } });

        PumpUntil(() => picker.ResolveRequestCount > 0);
        Settle(TimeSpan.FromMilliseconds(200));
        var popupBefore = picker.PopupRequestCount;

        // Scope and value changes while the popup is closed
        picker.ScopedTypes = new[] { typeof(IArmorGetter) };
        picker.FormKey = ((SkyrimMod) linkCache.ListedOrder[0]).Npcs.First().FormKey;
        PumpUntil(() => !picker.Found);
        Settle(TimeSpan.FromMilliseconds(200));

        Assert.Equal(popupBefore, picker.PopupRequestCount);
        window.Close();
    }

    [AvaloniaFact]
    public void ProgrammaticFormKeySet_TriggersSingleResolveWithoutReentry() {
        var (_, linkCache) = CreateEnvironment();
        var picker = new FormKeyPicker { LinkCache = linkCache };
        var window = CreateWindow(new StackPanel { Children = { picker } });

        PumpUntil(() => picker.ResolveRequestCount > 0);
        Settle(TimeSpan.FromMilliseconds(200));
        var before = picker.ResolveRequestCount;

        picker.FormKey = ((SkyrimMod) linkCache.ListedOrder[0]).Npcs.First().FormKey;
        PumpUntil(() => picker.Found);
        Settle(TimeSpan.FromMilliseconds(300));

        Assert.Equal(before + 1, picker.ResolveRequestCount);
        Assert.True(picker.Found);
        window.Close();
    }
}
