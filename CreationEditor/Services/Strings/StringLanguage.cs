using Mutagen.Bethesda.Strings;
using ReactiveUI.Primitives.Signals;
namespace CreationEditor.Services.Strings;

/// <summary>
/// An editable record that can refresh its translated string wrappers when the global string
/// language changes. Generated editable records implement this and register with the bridge.
/// </summary>
public interface INotifyLanguageChanged {
    /// <summary>
    /// Raises PropertyChanged for every translated string wrapper of the record.
    /// </summary>
    void RaiseLanguageChanged();
}

/// <summary>
/// Static access point for the language generated translated string wrappers read and write.
/// Editable records are created through user code without dependency injection, so the provider
/// publishes the current language here. Holds weak references to live records so they are notified
/// on language changes without keeping them alive.
/// </summary>
public static class StringLanguage {
    private static readonly List<WeakReference<INotifyLanguageChanged>> Records = [];
    private static readonly Signal<Language> ChangedLanguage = new();

    public static Language Current { get; private set; } = Language.English;

    public static IObservable<Language> Changed => ChangedLanguage;

    public static void Set(Language language) {
        if (Current == language) return;

        Current = language;
        ChangedLanguage.OnNext(language);

        lock (Records) {
            for (var i = Records.Count - 1; i >= 0; i--) {
                if (!Records[i].TryGetTarget(out var record)) {
                    Records.RemoveAt(i);
                    continue;
                }

                record.RaiseLanguageChanged();
            }
        }
    }

    public static void Register(INotifyLanguageChanged record) {
        lock (Records) {
            for (var i = Records.Count - 1; i >= 0; i--) {
                if (!Records[i].TryGetTarget(out var existing)) {
                    Records.RemoveAt(i);
                } else if (ReferenceEquals(existing, record)) {
                    return;
                }
            }

            Records.Add(new WeakReference<INotifyLanguageChanged>(record));
        }
    }
}
