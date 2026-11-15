using CreationEditor.Avalonia.Services.Avalonia;
using CreationEditor.Avalonia.ViewModels.Integrations;
using CreationEditor.Avalonia.Views.Integrations;
namespace CreationEditor.Avalonia.Services.Integrations;

public sealed class IntegrationsWindowService(
    Func<IntegrationsVM> integrationsVMFactory,
    IMainWindowProvider mainWindowProvider) : IIntegrationsWindowService {
    public void Open(Type? capabilityType = null) {
        if (mainWindowProvider.Current is not {} mainWindow) return;

        var integrationsVM = integrationsVMFactory();
        integrationsVM.SelectCategory(capabilityType);

        var integrationsWindow = new IntegrationsWindow(integrationsVM);
        _ = integrationsWindow.ShowDialog(mainWindow);
    }
}
