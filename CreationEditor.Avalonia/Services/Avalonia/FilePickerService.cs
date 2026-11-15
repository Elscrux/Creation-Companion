using Avalonia.Platform.Storage;
namespace CreationEditor.Avalonia.Services.Avalonia;

public sealed class FilePickerService(IMainWindowProvider mainWindowProvider) : IFilePickerService {
    public async Task<string?> PickFileAsync(
        string title,
        IReadOnlyList<FilePickerFileType>? filter = null) {
        if (mainWindowProvider.Current is not {} mainWindow) return null;

        var files = await mainWindow.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions {
            Title = title,
            FileTypeFilter = filter,
        });

        return files.FirstOrDefault()?.Path.LocalPath;
    }
}
