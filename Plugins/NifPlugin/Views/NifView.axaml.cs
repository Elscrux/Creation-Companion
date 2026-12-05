using Avalonia.Controls;
using Avalonia.Input;
using NifPlugin.Models;
using NifPlugin.ViewModels;
using ReactiveUI.Avalonia;
using Control = Avalonia.Controls.Control;
namespace NifPlugin.Views;

public partial class NifView : ReactiveUserControl<NifVM> {
    public NifView() {
        InitializeComponent();
    }

    public NifView(NifVM vm) : this() => DataContext = vm;

    private void Control_OnContextRequested(object? sender, ContextRequestedEventArgs e) {
        if (ViewModel is null) return;
        if (e.Source is not Control { DataContext: NifBlock block } control) return;

        var menuItems = ViewModel.GetMenuItems(block, this);
        var contextFlyout = new MenuFlyout { ItemsSource = menuItems };
        contextFlyout.ShowAt(control, true);
    }
}
