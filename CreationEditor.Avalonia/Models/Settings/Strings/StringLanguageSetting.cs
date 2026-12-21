using CreationEditor.Services.Settings;
using Mutagen.Bethesda.Strings;
using Newtonsoft.Json;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.Models.Settings.Strings;

[IReactiveObject]
public sealed partial class StringLanguageSetting : ISettingModel {
    [JsonProperty] [Reactive] public partial Language Language { get; set; } = Language.English;
}
