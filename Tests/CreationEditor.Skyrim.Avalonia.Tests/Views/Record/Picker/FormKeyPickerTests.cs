using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent2;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CreationEditor.Avalonia.Views.Record.Picker;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI.Primitives;
using Xunit;
namespace CreationEditor.Skyrim.Avalonia.Tests.Views.Record.Picker;

public sealed class FormKeyPickerTests {
    private static (SkyrimMod Mod, ILinkCache LinkCache) CreateEnvironment() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var npc = new Npc(mod) { EditorID = "TestNpc" };
        mod.Npcs.Add(npc);
        var armor = new Armor(mod) { EditorID = "TestArmor" };
        mod.Armors.Add(armor);
        return (mod, new[] { (ISkyrimModGetter) mod }.ToImmutableLinkCache());
    }

    private static Window CreateWindow(FormKeyPicker picker) {
        var window = new Window();
        window.Styles.Add(new Fluent2Theme());
        window.Styles.Add(LoadPickerStyles());
        window.Content = picker;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static Styles LoadPickerStyles() {
        var styles = new Styles();
        styles.Add(new StyleInclude(new Uri("avares://CreationEditor.Avalonia")) {
            Source = new Uri("avares://CreationEditor.Avalonia/Views/Record/Picker/FormKeyPicker.axaml"),
        });
        return styles;
    }

    private static void WaitUntil(Func<bool> condition, TimeSpan? timeout = null) {
        var stopwatch = Stopwatch.StartNew();
        var limit = timeout ?? TimeSpan.FromSeconds(5);
        while (!condition()) {
            if (stopwatch.Elapsed > limit) throw new TimeoutException("Condition was not met in time");

            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(10);
        }
    }

    [AvaloniaFact]
    public void SettingFormKey_ResolvesAndSetsFound() {
        var (_, linkCache) = CreateEnvironment();
        var picker = new FormKeyPicker { LinkCache = linkCache };
        var window = CreateWindow(picker);

        Assert.False(picker.Found);
        picker.FormKey = ((SkyrimMod) linkCache.ListedOrder[0]).Npcs.First().FormKey;

        WaitUntil(() => picker.Found);
        Assert.Equal(picker.FormKey, picker.FormLink.FormKey);
        window.Close();
    }

    [AvaloniaFact]
    public void SettingUnknownFormKey_ClearsFound() {
        var (_, linkCache) = CreateEnvironment();
        var picker = new FormKeyPicker { LinkCache = linkCache };
        var window = CreateWindow(picker);

        var npc = ((SkyrimMod) linkCache.ListedOrder[0]).Npcs.First();
        picker.FormKey = npc.FormKey;
        WaitUntil(() => picker.Found);

        picker.FormKey = new FormKey(npc.FormKey.ModKey, 0xDEADBEEF);
        WaitUntil(() => !picker.Found);
        Assert.False(picker.Found);
        window.Close();
    }

    [AvaloniaFact]
    public void TypingEditorID_ResolvesFormKey() {
        var (_, linkCache) = CreateEnvironment();
        var picker = new FormKeyPicker { LinkCache = linkCache };
        var window = CreateWindow(picker);

        var editorIdBox = picker.GetVisualDescendants().OfType<TextBox>().First(x => x.Name == "PART_EditorIDBox");
        editorIdBox.Text = "TestNpc";

        WaitUntil(() => picker.Found);
        var npc = ((SkyrimMod) linkCache.ListedOrder[0]).Npcs.First();
        Assert.Equal(npc.FormKey, picker.FormKey);
        window.Close();
    }

    [AvaloniaFact]
    public void TypingFormKeyStr_ResolvesFormKey() {
        var (_, linkCache) = CreateEnvironment();
        var picker = new FormKeyPicker { LinkCache = linkCache };
        var window = CreateWindow(picker);

        var npc = ((SkyrimMod) linkCache.ListedOrder[0]).Npcs.First();
        var formKeyBox = picker.GetVisualDescendants().OfType<TextBox>().First(x => x.Name == "PART_FormKeyBox");
        formKeyBox.Text = npc.FormKey.ToString();

        WaitUntil(() => picker.Found);
        Assert.Equal(npc.FormKey, picker.FormKey);
        window.Close();
    }

    [AvaloniaFact]
    public void ClearCommand_ResetsState() {
        var (_, linkCache) = CreateEnvironment();
        var picker = new FormKeyPicker { LinkCache = linkCache };
        var window = CreateWindow(picker);

        var npc = ((SkyrimMod) linkCache.ListedOrder[0]).Npcs.First();
        picker.FormKey = npc.FormKey;
        WaitUntil(() => picker.Found);

        using var clearSubscription = picker.ClearCommand.Execute(RxVoid.Default).SubscribePrimitives();
        WaitUntil(() => picker.FormKey.IsNull);
        WaitUntil(() => !picker.Found);

        Assert.Equal(FormKey.Null, picker.FormKey);
        Assert.False(picker.Found);
        window.Close();
    }

    [AvaloniaFact]
    public void ScopedTypes_RestrictResolution() {
        var (_, linkCache) = CreateEnvironment();
        var picker = new FormKeyPicker { LinkCache = linkCache, ScopedTypes = new[] { typeof(IArmorGetter) } };
        var window = CreateWindow(picker);

        var npc = ((SkyrimMod) linkCache.ListedOrder[0]).Npcs.First();
        picker.FormKey = npc.FormKey;

        WaitUntil(() => !picker.Found);
        Assert.False(picker.Found);
        window.Close();
    }

    [AvaloniaFact]
    public void ScopedRecords_RestrictResolution() {
        var (_, linkCache) = CreateEnvironment();
        var mod = (SkyrimMod) linkCache.ListedOrder[0];
        var armor = mod.Armors.First();
        var picker = new FormKeyPicker {
            LinkCache = linkCache,
            ScopedRecords = new List<IMajorRecordGetter> { armor },
        };
        var window = CreateWindow(picker);

        var npc = mod.Npcs.First();
        picker.FormKey = npc.FormKey;
        WaitUntil(() => !picker.Found);
        Assert.False(picker.Found);

        picker.FormKey = armor.FormKey;
        WaitUntil(() => picker.Found);
        Assert.True(picker.Found);
        window.Close();
    }

    [AvaloniaFact]
    public void Filter_RespectedOnResolve() {
        var (_, linkCache) = CreateEnvironment();
        var picker = new FormKeyPicker {
            LinkCache = linkCache,
            Filter = (_, editorId) => editorId != "TestNpc",
        };
        var window = CreateWindow(picker);

        var npc = ((SkyrimMod) linkCache.ListedOrder[0]).Npcs.First();
        picker.FormKey = npc.FormKey;

        WaitUntil(() => !picker.Found);
        Assert.False(picker.Found);
        window.Close();
    }

    [AvaloniaFact]
    public void FormKeyChanged_EmitsOnFormKeyChange() {
        var (_, linkCache) = CreateEnvironment();
        var picker = new FormKeyPicker { LinkCache = linkCache };
        var window = CreateWindow(picker);

        var changes = new List<FormKey>();
        using var subscription = picker.FormKeyChanged.SubscribePrimitives(formKey => changes.Add(formKey));

        var npc = ((SkyrimMod) linkCache.ListedOrder[0]).Npcs.First();
        picker.FormKey = npc.FormKey;

        WaitUntil(() => changes.Contains(npc.FormKey));
        Assert.Contains(npc.FormKey, changes);
        window.Close();
    }

    [AvaloniaFact]
    public void FiftyInstances_ActivateWithoutErrors() {
        var (_, linkCache) = CreateEnvironment();
        var window = new Window();
        window.Styles.Add(LoadPickerStyles());

        var stackPanel = new StackPanel();
        for (var i = 0; i < 50; i++) {
            stackPanel.Children.Add(new FormKeyPicker { LinkCache = linkCache });
        }
        window.Content = stackPanel;
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(50, stackPanel.Children.OfType<FormKeyPicker>().Count());
        window.Close();
    }

    [AvaloniaFact]
    public void Popup_OpensAndListsRecords() {
        var (_, linkCache) = CreateEnvironment();
        var picker = new FormKeyPicker { LinkCache = linkCache };
        var window = CreateWindow(picker);

        picker.InSearchMode = true;

        WaitUntil(() => picker.ApplicableEditorIDs is { Count: > 0 });
        Assert.Equal(2, picker.ApplicableEditorIDs!.Count);
        window.Close();
    }

    [AvaloniaFact]
    public void PopupOpen_PopulatesSelectableTypesAndMods() {
        var (_, linkCache) = CreateEnvironment();
        var picker = new FormKeyPicker { LinkCache = linkCache };
        var window = CreateWindow(picker);

        picker.InSearchMode = true;

        WaitUntil(() => picker.SelectableTypes is { Count: > 0 });
        Assert.Contains(picker.SelectableTypes!, t => t.Type == typeof(INpcGetter));
        Assert.True(picker.AnyTypeSelected);

        WaitUntil(() => picker.SelectableMods is { Count: > 0 });
        Assert.Equal(linkCache.ListedOrder.Count, picker.SelectableMods!.Count);
        Assert.True(picker.AnyModSelected);
        window.Close();
        window.Close();
    }
}
