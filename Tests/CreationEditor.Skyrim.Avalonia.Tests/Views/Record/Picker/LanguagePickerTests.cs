using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Avalonia.Models.Settings.Strings;
using CreationEditor.Avalonia.Services.Strings;
using CreationEditor.Avalonia.ViewModels.Setting.Strings;
using CreationEditor.Avalonia.Views.Record.Picker;
using CreationEditor.Services.Settings;
using CreationEditor.Services.Strings;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Strings;
using Xunit;
namespace CreationEditor.Skyrim.Avalonia.Tests.Views.Record.Picker;

public sealed class LanguagePickerTests {
    private sealed class StubSettingImporter<TSetting> : ISettingImporter<TSetting> where TSetting : class, ISettingModel {
        public TSetting? Import(ISetting setting) => null;
    }

    private static StringLanguageProvider CreateProvider() => new(
        [Language.English, Language.German, Language.French],
        new StubSettingImporter<StringLanguageSetting>());

    [AvaloniaFact]
    public void Picker_SwitchesGlobalLanguage_AndRefreshesBoundStrings() {
        StringLanguage.Set(Language.English);
        var provider = CreateProvider();
        var settingVM = new StringLanguageSettingVM(provider);

        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var book = new Book(mod) {
            EditorID = "TestBook",
            Name = new TranslatedString(Language.English, "Test Book"),
        };
        var editable = new EditableBook(book);
        var journal = new EditJournal();
        journal.Attach(editable);

        var picker = new LanguagePicker();
        picker[!LanguagePicker.LanguageProperty] = new Binding(nameof(StringLanguageSettingVM.SelectedLanguage)) {
            Source = settingVM,
            Mode = BindingMode.TwoWay,
        };

        var nameBox = new TextBox();
        nameBox[!TextBox.TextProperty] = new Binding(nameof(EditableBook.NameStr)) {
            Source = editable,
            Mode = BindingMode.TwoWay,
        };

        var window = new Window { Content = new StackPanel { Children = { picker, nameBox } } };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Test Book", nameBox.Text);

        // Switch the language through the picker
        picker.Language = Language.German;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(Language.German, StringLanguage.Current);
        Assert.Equal(Language.German, settingVM.SelectedLanguage);

        // The name has no German string, so the display falls back to English
        Assert.Equal("Test Book", nameBox.Text);

        // Editing in German journals under the German language and refreshes on switching back
        nameBox.Text = "Deutsches Buch";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Deutsches Buch", editable.NameStr);

        picker.Language = Language.English;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Test Book", nameBox.Text);

        journal.Undo();
        Dispatcher.UIThread.RunJobs();
        picker.Language = Language.German;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Test Book", nameBox.Text);
    }
}
