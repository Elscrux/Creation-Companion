using CreationEditor.Services.Settings;
using Newtonsoft.Json;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.Models.Settings.Save;

[IReactiveObject]
public sealed partial class SaveSettings : ISettingModel {
    [JsonProperty] [Reactive] public partial SaveLocation SaveLocation { get; set; }
    [JsonProperty] [Reactive] public partial string DataRelativeOrFullCustomSaveLocation { get; set; } = string.Empty;

    [JsonProperty] [Reactive] public partial bool RemoveIdenticalToMasterRecords { get; set; } = false;
}
