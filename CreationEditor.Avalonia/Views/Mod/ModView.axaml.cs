using CreationEditor.Avalonia.ViewModels.Mod;
using ReactiveUI.Avalonia;
namespace CreationEditor.Avalonia.Views.Mod;

public partial class ModView : ReactiveUserControl<IModGetterVM> {
    public ModView() {
        InitializeComponent();
    }
}
