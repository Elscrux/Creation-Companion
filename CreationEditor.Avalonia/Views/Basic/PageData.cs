using Avalonia;
using Avalonia.Controls.Templates;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.Views.Basic;

public sealed partial class PageData : AvaloniaObject {
    [GeneratedStyledProperty] public partial IDataTemplate DataTemplate { get; set; }
    [GeneratedStyledProperty] public partial ReactiveCommand<RxVoid, RxVoid>? OnNext { get; set; }
    [GeneratedStyledProperty(DefaultValue = "Next")] public partial string? NextButtonText { get; set; }
}
