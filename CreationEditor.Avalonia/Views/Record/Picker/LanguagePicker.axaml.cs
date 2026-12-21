using System.Collections;
using Avalonia;
using Avalonia.Controls;
using Mutagen.Bethesda.Strings;
namespace CreationEditor.Avalonia.Views.Record.Picker;

/// <summary>
/// Selects the language localized strings are viewed and edited in. Bound to the editor's language
/// property, which writes through to the global string language.
/// </summary>
public partial class LanguagePicker : UserControl {
    [GeneratedStyledProperty] public partial IEnumerable? AvailableLanguages { get; set; }
    [GeneratedStyledProperty] public partial Language Language { get; set; }

    public LanguagePicker() {
        InitializeComponent();
    }
}
