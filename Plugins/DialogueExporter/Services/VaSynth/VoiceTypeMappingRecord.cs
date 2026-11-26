using CsvHelper;
namespace DialogueExporter.Services.VaSynth;

public class VoiceTypeMappingRecord {
    [field: CsvEnumName("VoiceType")] public string VoiceType { get; set; } = "";
    [field: CsvEnumName("xVASynth model")] public string Model { get; set; } = "";
}
