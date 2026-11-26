using LeveledList.ViewModels;
using ReactiveUI.Avalonia;
namespace LeveledList.Views;

public partial class WorkflowConfiguration : ReactiveUserControl<GenerationConfigurationVM> {
    public WorkflowConfiguration() {
        InitializeComponent();
    }
}
