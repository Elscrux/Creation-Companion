namespace CreationEditor.Avalonia.Services.Avalonia;

public interface IFolderPickerService {
    Task<string?> PickFolderAsync(string title);
}
