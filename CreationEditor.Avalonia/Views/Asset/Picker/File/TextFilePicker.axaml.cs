using Avalonia;
namespace CreationEditor.Avalonia.Views.Asset.Picker.File;

public partial class TextFilePicker : AFilePicker {
    [GeneratedStyledProperty] public partial string? PlaceholderText { get; set; }
    [GeneratedStyledProperty] public partial bool AllowTextEdit { get; set; }
}
