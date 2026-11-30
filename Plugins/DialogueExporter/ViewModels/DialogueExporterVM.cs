using System.IO.Abstractions;
using CreationEditor;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Avalonia.ViewModels.Mod;
using CreationEditor.Services.Environment;
using CreationEditor.Services.Mutagen.References;
using DialogueExporter.Services.VaSynth;
using DialogueExporter.Services.VoiceSheets;
using DialogueExporter.Services.VoiceSheets.Writer;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
namespace DialogueExporter.ViewModels;

public sealed partial class DialogueExporterVM : ViewModel {
    public static IReadOnlyList<InclusionMode> InclusionModes { get; } = Enum.GetValues<InclusionMode>();

    private readonly IFileSystem _fileSystem;
    private readonly IEditorEnvironment _editorEnvironment;
    private readonly ExportVaSynth _exportVaSynth;
    private readonly ExportVoiceSheets _exportVoiceSheets;
    private readonly WriteXlsx _writeXlsx;
    private readonly WriteOverviewXlsx _writeOverviewXlsx;
    public IReadOnlyList<string> VocoderOptions { get; } = ["hifi", "quickanddirty", "waveglow", "waveglowBIGq"];

    [Reactive] public partial string VoiceLineOutputFolder { get; set; } = string.Empty;
    [Reactive] public partial string VaSynthOutputFile { get; set; } = string.Empty;
    [Reactive] public partial string VoiceTypeMappingCsvFile { get; set; } = string.Empty;
    [Reactive] public partial string QuestFilterRegex { get; set; } = ".*";
    [Reactive] public partial string Vocoder { get; set; } = "hifi";
    [Reactive] public partial InclusionMode InclusionMode { get; set; } = InclusionMode.All;

    public IReferenceService ReferenceService { get; }
    public SingleModPickerVM ExportModPickerVM { get; }

    public IObservable<bool> CanExportVoiceSheets { get; set; }
    public IObservable<bool> CanExportVaSynth { get; set; }

    public DialogueExporterVM(
        IFileSystem fileSystem,
        IReferenceService referenceService,
        IEditorEnvironment editorEnvironment,
        ExportVaSynth exportVaSynth,
        ExportVoiceSheets exportVoiceSheets,
        WriteXlsx writeXlsx,
        WriteOverviewXlsx writeOverviewXlsx,
        Func<SingleModPickerVMOptions, SingleModPickerVM> modPickerVMFactory) {
        _fileSystem = fileSystem;
        _editorEnvironment = editorEnvironment;
        _exportVaSynth = exportVaSynth;
        _exportVoiceSheets = exportVoiceSheets;
        _writeXlsx = writeXlsx;
        _writeOverviewXlsx = writeOverviewXlsx;
        ReferenceService = referenceService;
        ExportModPickerVM = modPickerVMFactory(new SingleModPickerVMOptions {
            DefaultValueFilter = mod => mod.ModKey == editorEnvironment.ActiveMod.ModKey,
        });

        var voiceLineOutputValid = this.WhenAnyValue(x => x.VoiceLineOutputFolder).Select(x => !x.IsNullOrWhiteSpace());
        var xVaSynthOutputValid = this.WhenAnyValue(x => x.VaSynthOutputFile).Select(x => !x.IsNullOrWhiteSpace());
        var voiceTypeMappingCsvValid = this.WhenAnyValue(x => x.VoiceTypeMappingCsvFile).Select(x => !x.IsNullOrWhiteSpace());
        var referencesLoaded = referenceService.IsLoadingRecordReferences.Negate();
        CanExportVoiceSheets = referencesLoaded
            .CombineLatest(
                ExportModPickerVM.HasModSelected,
                voiceLineOutputValid,
                (a, b, c) => a && b && c)
            .ObserveOnGui();

        var csvValid = this.WhenAnyValue(x => x.VoiceTypeMappingCsvFile).Select(csv => fileSystem.File.Exists(csv));
        var vocoderValid = this.WhenAnyValue(x => x.Vocoder).Select(vocoder => !vocoder.IsNullOrEmpty());
        CanExportVaSynth = referencesLoaded
            .CombineLatest(
                ExportModPickerVM.HasModSelected,
                xVaSynthOutputValid,
                csvValid,
                vocoderValid,
                voiceTypeMappingCsvValid,
                (a, b, c, d, e, f) => a && b && c && d && e && f)
            .ObserveOnGui();
    }

    [ReactiveCommand(RunInBackground = true, CanExecute = nameof(CanExportVoiceSheets))]
    private void ExportVoiceSheets() {
        var selectedMod = _editorEnvironment.ResolveMod(ExportModPickerVM.SelectedMod?.ModKey);
        if (selectedMod is null) return;

        if (VoiceLineOutputFolder.IsNullOrWhiteSpace()) return;

        if (!_fileSystem.Directory.Exists(VoiceLineOutputFolder)) {
            _fileSystem.Directory.CreateDirectory(VoiceLineOutputFolder);
        }

        var lines = _exportVoiceSheets.GetLines(selectedMod, InclusionMode).ToArray();
        _writeXlsx.Write(lines, VoiceLineOutputFolder);
        var overviewPath = _fileSystem.Path.Combine(VoiceLineOutputFolder, "SpeakerOverview.xlsx");
        _writeOverviewXlsx.WriteOverview(lines, overviewPath);
    }

    [ReactiveCommand(RunInBackground = true, CanExecute = nameof(CanExportVaSynth))]
    private void ExportVaSynth() {
        var selectedMod = _editorEnvironment.ResolveMod(ExportModPickerVM.SelectedMod?.ModKey);
        if (selectedMod is null) return;

        if (!_fileSystem.File.Exists(VoiceTypeMappingCsvFile)) return;

        if (VaSynthOutputFile.IsNullOrWhiteSpace()) return;

        var directoryPath = _fileSystem.Path.GetDirectoryName(VaSynthOutputFile);
        if (directoryPath is null) return;

        if (!_fileSystem.Directory.Exists(directoryPath)) {
            _fileSystem.Directory.CreateDirectory(directoryPath);
        }

        _exportVaSynth.Export(selectedMod, VoiceTypeMappingCsvFile, VaSynthOutputFile, QuestFilterRegex, Vocoder);
    }
}
