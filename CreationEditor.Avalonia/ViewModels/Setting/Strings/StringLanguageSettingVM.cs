using CreationEditor.Avalonia.Models.Settings.Strings;
using CreationEditor.Avalonia.Services.Strings;
using CreationEditor.Services.Lifecycle;
using CreationEditor.Services.Settings;
using Mutagen.Bethesda.Strings;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.ViewModels.Setting.Strings;

public sealed class StringLanguageSettingVM : ViewModel, ISettingNode, ILifecycleTask {
    public string Name => "Strings";
    public Type? Parent => null;
    public List<ISettingNode> Children { get; } = [];

    public ISettingModel Model => Provider.Setting;
    public StringLanguageSetting Setting => Provider.Setting;

    public IStringLanguageProvider Provider { get; }

    /// <summary>
    /// The language translated strings are viewed and edited in. Changing it switches the global
    /// language for every open record editor.
    /// </summary>
    public Language SelectedLanguage {
        get => Provider.Language;
        set => Provider.Set(value);
    }

    public StringLanguageSettingVM(IStringLanguageProvider provider) {
        Provider = provider;

        provider.LanguageChanged
            .SubscribePrimitives(_ => this.RaisePropertyChanged(nameof(SelectedLanguage)))
            .DisposeWith(Disposables);
    }

    public void PreStartup() { }

    public void PostStartupAsync(CancellationToken token) {
        Apply();
    }

    public void OnExit() { }

    public void Apply() {
        Provider.Set(Setting.Language);
    }
}
