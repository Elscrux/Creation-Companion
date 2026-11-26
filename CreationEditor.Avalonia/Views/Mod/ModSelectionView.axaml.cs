using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using CreationEditor.Avalonia.ViewModels.Mod;
using CreationEditor.Avalonia.Views.Dialog;
using ReactiveUI.Avalonia;
namespace CreationEditor.Avalonia.Views.Mod;

public partial class ModSelectionView : ReactiveUserControl<ModSelectionVM> {
    [GeneratedStyledProperty] public partial SaveDialog DataSourceSelectionPopup { get; set; }

    public ModSelectionView() {
        InitializeComponent();
    }

    public ModSelectionView(ModSelectionVM modSelectionVM) : this() {
        DataContext = modSelectionVM;
    }

    protected override void OnLoaded(RoutedEventArgs e) {
        base.OnLoaded(e);

        if (DataContext is not ModSelectionVM modSelectionVM) return;

        var window = this.FindLogicalAncestorOfType<Window>();
        if (window is null) return;

        modSelectionVM.RefreshListings();
    }

    private void OpenDataSourceSelectionView(object? sender, RoutedEventArgs e) {
        DataSourceSelectionPopup.Show();
    }
}
