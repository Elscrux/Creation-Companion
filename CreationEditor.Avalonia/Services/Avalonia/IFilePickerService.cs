using Avalonia.Platform.Storage;
namespace CreationEditor.Avalonia.Services.Avalonia;

public interface IFilePickerService {
    Task<string?> PickFileAsync(
        string title,
        IReadOnlyList<FilePickerFileType>? filter = null);
}
