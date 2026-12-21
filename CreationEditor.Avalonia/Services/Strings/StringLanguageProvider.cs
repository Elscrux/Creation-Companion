using CreationEditor.Avalonia.Models.Settings.Strings;
using CreationEditor.Services.Settings;
using CreationEditor.Services.Strings;
using Mutagen.Bethesda.Strings;
using ReactiveUI.Primitives.Signals;
namespace CreationEditor.Avalonia.Services.Strings;

public sealed class StringLanguageProvider(
    IEnumerable<Language> availableLanguages,
    ISettingImporter<StringLanguageSetting> settingsImporter) : IStringLanguageProvider {
    private readonly Signal<Language> _languageChanged = new();
    private readonly Signal<Language> _beforeLanguageChanged = new();

    public Language Language => StringLanguage.Current;

    public IObservable<Language> LanguageChanged => _languageChanged;

    public IObservable<Language> BeforeLanguageChanged => _beforeLanguageChanged;

    public IReadOnlyList<Language> AvailableLanguages { get; } = availableLanguages.ToArray();

    public StringLanguageSetting Setting { get; } = settingsImporter.Import(SettingNode.Instance) ?? new StringLanguageSetting();

    public void Set(Language language) {
        if (language == Language) return;

        _beforeLanguageChanged.OnNext(language);
        StringLanguage.Set(language);
        Setting.Language = language;
        _languageChanged.OnNext(language);
    }

    private sealed class SettingNode : ISetting {
        public static readonly SettingNode Instance = new();

        public string Name => "Strings";
        public ISettingModel Model => null!;
        public void Apply() {}
    }
}
