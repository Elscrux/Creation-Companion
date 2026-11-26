using Avalonia;
using Avalonia.Media;
using CreationEditor.Avalonia.ViewModels;
using FluentAvalonia.UI.Windowing;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.Views;

public partial class MainWindow : FAAppWindow, IViewFor<MainVM> {
    [GeneratedStyledProperty] public partial MainVM? ViewModel { get; set; }

    object? IViewFor.ViewModel {
        get => ViewModel;
        set => ViewModel = (MainVM?) value;
    }

    public MainWindow() {
        InitializeComponent();

        TitleBar.ExtendsContentIntoTitleBar = true;

        var anyDialogVisible = ModSelectionPopup.GetObservable(IsVisibleProperty)
            .CombineLatest(DataSourceSelectionPopup.GetObservable(IsVisibleProperty), (a, b) => a || b);

        DockPanel[!IsHitTestVisibleProperty] = anyDialogVisible.Select(x => !x).ToBinding();
        DockPanel.Effect = new BlurEffect {
            [!BlurEffect.RadiusProperty] = anyDialogVisible.Select(x => x ? 5.0 : 0.0).ToBinding(),
        };

        this.GetObservable(DataContextProperty).SubscribePrimitives(OnDataContextUpdated);
        this.GetObservable(ViewModelProperty).SubscribePrimitives(OnViewModelUpdated);
    }

    private void OnDataContextUpdated(object? value) {
        ViewModel = value as MainVM;

        if (ViewModel is null) return;

        if (ViewModel.IsEnvironmentUninitialized()) {
            ModSelectionPopup.Show();
        } else {
            ModSelectionPopup.CancelEnabledFromStart = true;
        }
    }

    private void OnViewModelUpdated(object? value) {
        if (value is null) {
            ClearValue(DataContextProperty);
        } else if (DataContext != value) {
            DataContext = value;
        }
    }
}
