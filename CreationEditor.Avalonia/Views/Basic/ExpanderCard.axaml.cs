using Avalonia;
using Avalonia.Controls;
using FluentAvalonia.UI.Controls;
namespace CreationEditor.Avalonia.Views.Basic;

public partial class ExpanderCard : Expander {
    [GeneratedStyledProperty] public partial FASymbol Icon { get; set; }
    [GeneratedStyledProperty] public partial Control? IconControl { get; set; }
    [GeneratedStyledProperty] public partial string? Description { get; set; }
}
