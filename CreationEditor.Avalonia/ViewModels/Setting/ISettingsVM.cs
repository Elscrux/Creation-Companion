using CreationEditor.Services.Settings;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.ViewModels.Setting;

public interface ISettingsVM {
    IEnumerable<ISettingNode> RootSettings { get; }
    ISettingNode? SelectedSetting { get; set; }

    ReactiveCommand<RxVoid, RxVoid> SaveCommand { get; }
}
