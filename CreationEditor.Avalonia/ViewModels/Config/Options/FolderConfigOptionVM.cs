using CreationEditor.Avalonia.Services.Avalonia;
using CreationEditor.Services.Config;
using CreationEditor.Services.Config.Options;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.ViewModels.Config.Options;

public sealed partial class FolderConfigOptionVM(
    FolderConfigOption option,
    IFolderPickerService folderPickerService) : ViewModel, IConfigOptionVM {
    public IConfigOption Option => FolderOption;
    public FolderConfigOption FolderOption { get; } = option;

    [Reactive] public partial bool IsActive { get; set; } = !option.IsOptional || option.IsOptionalInitiallyActive;

    [Reactive] public partial string FolderPath { get; set; } = option.DefaultValue;

    [ReactiveCommand]
    private async Task PickFolder() {
        var folderPath = await folderPickerService.PickFolderAsync(Option.Name);
        if (folderPath is not null) FolderPath = folderPath;
    }

    public IObservable<object?> ValueChanged => this.WhenAnyValue(x => x.FolderPath).Select(x => (object?) x);

    public object? Value {
        get => FolderPath;
        set {
            if (value is string s) {
                FolderPath = s;
            }
        }
    }

    public IObservable<ConfigOptionValidationError?> ValidationErrorChanged => this.WhenAnyValue(x => x.FolderPath)
        .Select(s => FolderOption?.Validate?.Invoke(s));
}
