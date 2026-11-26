using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.Views.Asset.Picker.Folder;

public partial class AFolderPicker : ActivatableTemplatedControl {
    [GeneratedStyledProperty(DefaultValue = "Pick")] public partial string Title { get; set; }
    [GeneratedStyledProperty] public partial string? FolderPath { get; set; }
    [GeneratedStyledProperty] public partial ReactiveCommand<RxVoid, RxVoid> Pick { get; set; }

    private IStorageFolder? _startFolder;

    protected override void WhenActivated() {
        base.WhenActivated();

        if (Pick is null) Pick = ReactiveCommand.CreateFromTask(PickImpl);
    }

    public async Task PickImpl() {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null) return;

        var storageProvider = topLevel.StorageProvider;
        var folderPickerOpenOptions = new FolderPickerOpenOptions {
            Title = Title,
            SuggestedStartLocation = _startFolder,
        };

        // Open dialog
        var pickedFolders = await storageProvider.OpenFolderPickerAsync(folderPickerOpenOptions);

        // Process results
        var pickedFolder = pickedFolders.FirstOrDefault();
        if (pickedFolder is not null) _startFolder = pickedFolder;
        FolderPath = pickedFolder?.Path.LocalPath.TrimEnd('\\');
    }
}
