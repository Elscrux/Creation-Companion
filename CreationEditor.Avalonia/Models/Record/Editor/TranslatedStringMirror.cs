using System.ComponentModel;
using Mutagen.Bethesda.Strings;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;
namespace CreationEditor.Avalonia.Models.Record.Editor;

/// <summary>
/// Mirrors a translated string field of an editable record for the current global string language.
/// </summary>
public static class TranslatedStringMirror {
    /// <summary>
    /// Keeps a mirror of a translated string field in sync with the current global string language.
    /// The mirror is re-read whenever the record changes or the language switches, pending mirror
    /// edits are committed into the active language right before the language switches, and user
    /// edits of the mirror are written back through the record's language-aware journaling setter.
    /// </summary>
    public static IDisposable Bind(
        INotifyPropertyChanged record,
        INotifyPropertyChanged mirrorOwner,
        string fieldId,
        string mirrorPropertyName,
        Func<Language> language,
        Func<string?> getMirror,
        Action<string?> setMirror,
        Func<Language, string?> read,
        Action<Language, string?> write,
        IObservable<Language> languageChanged,
        IObservable<Language> commitRequested) {
        var disposables = new MultipleDisposable();
        var isSyncing = false;

        void SyncMirror() {
            var value = read(language());
            if (EqualityComparer<string?>.Default.Equals(getMirror(), value)) return;

            isSyncing = true;
            try {
                setMirror(value);
            } finally {
                isSyncing = false;
            }
        }

        // Initial sync and resync on record changes and language switches
        ObservePropertyChanged(record, disposables)
            .Where(name => name is not null && name.StartsWith(fieldId, StringComparison.Ordinal))
            .Select(_ => RxVoid.Default)
            .Merge(languageChanged.Select(_ => RxVoid.Default))
            .StartWith(RxVoid.Default)
            .SubscribePrimitives(_ => SyncMirror())
            .DisposeWith(disposables);

        // Commit pending mirror content into the active language right before a language switch
        commitRequested
            .SubscribePrimitives(_ => {
                var currentLanguage = language();
                var mirrorValue = getMirror();
                if (EqualityComparer<string?>.Default.Equals(mirrorValue, read(currentLanguage))) return;

                write(currentLanguage, mirrorValue);
            })
            .DisposeWith(disposables);

        // Write user edits back through the journaling setter, mirror resyncs are skipped
        ObservePropertyChanged(mirrorOwner, disposables)
            .Where(name => name == mirrorPropertyName && !isSyncing)
            .SubscribePrimitives(_ => write(language(), getMirror()))
            .DisposeWith(disposables);

        return disposables;
    }

    private static IObservable<string?> ObservePropertyChanged(INotifyPropertyChanged owner, MultipleDisposable disposables) {
        var signal = new Signal<string?>();
        PropertyChangedEventHandler handler = (_, e) => signal.OnNext(e.PropertyName);
        owner.PropertyChanged += handler;
        disposables.Add(new ActionDisposable(() => owner.PropertyChanged -= handler));
        return signal;
    }
}
