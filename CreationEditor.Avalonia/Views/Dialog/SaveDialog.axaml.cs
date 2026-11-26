using Avalonia;
using Avalonia.Controls;
using CreationEditor.Avalonia.ViewModels.Dialog;
using ReactiveUI.Avalonia;
namespace CreationEditor.Avalonia.Views.Dialog;

public partial class SaveDialog : ReactiveUserControl<ISaveDialogVM> {
    [GeneratedStyledProperty] public partial bool CancelEnabledFromStart { get; set; }
    [GeneratedStyledProperty] public partial string Title { get; set; }
    [GeneratedStyledProperty] public partial Control Dialog { get; set; }

    public SaveDialog() {
        InitializeComponent();
    }

    public SaveDialog(ISaveDialogVM vm) : this() => DataContext = vm;

    public void Show() => IsVisible = true;
    public void Hide() {
        IsVisible = false;
        CancelButton.IsEnabled = true;
    }

    public async Task SaveAndHide() {
        if (ViewModel is not null && await ViewModel.Save()) {
            Hide();
        }
    }
}
