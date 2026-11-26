using CsvHelper;
namespace DialogueExporter.Services.VaSynth;

public sealed class VaSynthRecord {
    [field: CsvEnumName("game_id")] public string GameId { get; set; } = "";
    [field: CsvEnumName("voice_id")] public string VoiceId { get; set; } = "";
    [field: CsvEnumName("text")] public string Text { get; set; } = "";
    [field: CsvEnumName("vc_style")] public string VcStyle { get; set; } = "";
    [field: CsvEnumName("vocoder")] public string Vocoder { get; set; } = "";
    [field: CsvEnumName("out_path")] public string OutPath { get; set; } = "";
    [field: CsvEnumName("pacing")] public string Pacing { get; set; } = "";
}
