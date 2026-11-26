using Avalonia;
using Avalonia.Controls;
namespace CreationEditor.Avalonia.Views.Reference;

public partial class ReferenceList : UserControl {
    [GeneratedStyledProperty] public partial IEnumerable<TabItem> Tabs { get; set; }

    public ReferenceList() {
        InitializeComponent();
    }

    public ReferenceList(params IEnumerable<TabItem> tabs) : this() {
        Tabs = tabs;
    }
}
