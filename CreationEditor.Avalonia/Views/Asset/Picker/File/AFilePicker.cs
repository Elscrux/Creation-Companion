using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.Views.Asset.Picker.File;

public partial class AFilePicker : ActivatableTemplatedControl {
    [GeneratedStyledProperty(DefaultValue = "Pick")] public partial string Title { get; set; }
    [GeneratedStyledProperty] public partial IReadOnlyList<FilePickerFileType>? Filter { get; set; }
    [GeneratedStyledProperty] public partial string? FilePath { get; set; }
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
        var filePickerOpenOptions = new FilePickerOpenOptions {
            Title = Title,
            SuggestedStartLocation = _startFolder,
            SuggestedFileName = null,
            FileTypeFilter = Filter,
        };

        // Open dialog
        var pickedFiles = await storageProvider.OpenFilePickerAsync(filePickerOpenOptions);

        // Process results
        var pickedFile = pickedFiles.FirstOrDefault();
        if (pickedFile is not null) _startFolder = await pickedFile.GetParentAsync();
        FilePath = pickedFile?.Path.LocalPath;
    }
}
