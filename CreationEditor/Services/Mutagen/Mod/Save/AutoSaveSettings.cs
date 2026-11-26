using CreationEditor.Services.Settings;
using Newtonsoft.Json;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Services.Mutagen.Mod.Save;

[IReactiveObject]
public sealed partial class AutoSaveSettings : ISettingModel {
    [JsonProperty] [Reactive] public partial bool OnShutdown { get; set; } = true;
    [JsonProperty] [Reactive] public partial bool OnInterval { get; set; } = true;
    [JsonProperty] [Reactive] public partial double IntervalInMinutes { get; set; } = 5;
    [JsonProperty] [Reactive] public partial int MaxAutoSaveCount { get; set; } = 10;
}
