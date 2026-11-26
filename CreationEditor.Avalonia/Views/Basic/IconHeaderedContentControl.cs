using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using FluentAvalonia.UI.Controls;
namespace CreationEditor.Avalonia.Views.Basic;

public partial class IconHeaderedContentControl : HeaderedContentControl {
    [GeneratedStyledProperty] public partial FASymbol Icon { get; set; }
    [GeneratedStyledProperty] public partial Control? IconControl { get; set; }
    [GeneratedStyledProperty] public partial string? Description { get; set; }
}
