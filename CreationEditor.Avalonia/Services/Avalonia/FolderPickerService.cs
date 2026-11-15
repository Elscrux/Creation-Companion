using Avalonia.Platform.Storage;
namespace CreationEditor.Avalonia.Services.Avalonia;

public sealed class FolderPickerService(IMainWindowProvider mainWindowProvider) : IFolderPickerService {
    public async Task<string?> PickFolderAsync(string title) {
        if (mainWindowProvider.Current is not {} mainWindow) return null;

        var folders = await mainWindow.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions {
            Title = title,
        });

        return folders.FirstOrDefault()?.Path.LocalPath.TrimEnd('\\');
    }
}
