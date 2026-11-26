using CreationEditor.Avalonia.ViewModels.Logging;
using ReactiveUI.Avalonia;
namespace CreationEditor.Avalonia.Views.Logging;

public partial class LogView : ReactiveUserControl<ILogVM> {
    public LogView() {
        InitializeComponent();
    }

    public LogView(ILogVM logVM) : this() => DataContext = logVM;
}
