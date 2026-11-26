using LeveledList.ViewModels;
using ReactiveUI.Avalonia;
namespace LeveledList.Views;

public partial class TiersView : ReactiveUserControl<TiersVM> {
    public TiersView() {
        InitializeComponent();
    }
}
