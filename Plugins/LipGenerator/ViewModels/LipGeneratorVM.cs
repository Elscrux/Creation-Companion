using System.IO.Abstractions;
using CreationEditor;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Avalonia.ViewModels.Asset.Picker.File;
using CreationEditor.Avalonia.ViewModels.Config;
using CreationEditor.Avalonia.ViewModels.Config.Options;
using CreationEditor.Avalonia.ViewModels.DataSource;
using CreationEditor.Services.Config;
using CreationEditor.Services.DataSource;
using LipGenerator.Services;
using Mutagen.Bethesda.Skyrim.Assets;
using Noggog;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
using Serilog;
namespace LipGenerator.ViewModels;

public sealed partial class LipGeneratorVM : ViewModel {
    private readonly IFileSystem _fileSystem;
    private readonly ILogger _logger;
    private readonly LipFileGenerator _lipFileGenerator;

    public SingleDataSourcePickerVM DataSourcePicker { get; }
    public MultiFilePickerVM MultiFilePicker { get; }

    /// <summary>Config view model for the lip generator, lip fuzer and audio encoder integrations</summary>
    public ConfigVM ConfigVM { get; }

    [Reactive] public partial bool CleanupFiles { get; set; } = true;
    [Reactive] public partial int ParallelizationDegree { get; set; } = Math.Max(1, Environment.ProcessorCount - 1);

    public double MinParallelizationDegree => 1;
    public double MaxParallelizationDegree => Environment.ProcessorCount;

    // Progress tracking
    [Reactive] public partial bool IsGenerating { get; set; }
    [Reactive] public partial int ProgressValue { get; set; }
    [Reactive] public partial string ProgressText { get; set; } = string.Empty;

    public IObservable<bool> CanGenerateLip { get; }

    public LipGeneratorVM(
        Func<SingleDataSourcePickerVMOptions, SingleDataSourcePickerVM> dataSourcePickerVMFactory,
        Func<MultiFilePickerVMOptions, MultiFilePickerVM> multiFilePickerVMFactory,
        IFileSystem fileSystem,
        ILogger logger,
        LipFileGenerator lipFileGenerator,
        IConfigVMFactory configVMFactory) {
        _fileSystem = fileSystem;
        _logger = logger;
        _lipFileGenerator = lipFileGenerator;
        DataSourcePicker = dataSourcePickerVMFactory(new SingleDataSourcePickerVMOptions {
            Filter = d => !d.IsReadOnly,
            DefaultValueFilter = d => EnumerateVoiceFileEntries(d).Any(),
        });
        MultiFilePicker = multiFilePickerVMFactory(new MultiFilePickerVMOptions {
            FileSystem = fileSystem,
            FileEntriesProvider = () => EnumerateVoiceFileEntries(DataSourcePicker.SelectedDataSource),
        });

        // Rebuild the file selection whenever the data source changes
        DataSourcePicker.SelectedDataSourceChanged
            .ThrottleShort()
            .SubscribePrimitives(dataSource => {
                MultiFilePicker.RootDirectory = GetWatchedVoiceDirectory(dataSource);
            })
            .DisposeWith(Disposables);

        ConfigVM = configVMFactory.Create(new LipGeneratorConfig());
        ConfigVM.DisposeWith(Disposables);

        CanGenerateLip = this.WhenAnyValue(x => x.DataSourcePicker.SelectedDataSource)
            .CombineLatest(MultiFilePicker.HasSelection,
                ConfigVM.ConfigChanged,
                (dataSource, hasSelection, _) => dataSource is not null
                 && hasSelection
                 && ConfigVM.OptionVMs
                        .OfType<IntegrationConfigOptionVM>()
                        .All(x => x.SelectedIntegration is not null))
            .ObserveOnGui();
    }

    [ReactiveCommand(CanExecute = nameof(CanGenerateLip))]
    private void GenerateLip() {
        var dataSource = DataSourcePicker.SelectedDataSource;
        if (dataSource is null) {
            _logger.Here().Error("No data source selected");
            return;
        }

        var configValues = ConfigVM.GetConfigValues();
        var lipGeneratorConfig = configValues.TryGet(LipGeneratorConfig.LipGeneratorOption);
        var fuzGeneratorConfig = configValues.TryGet(LipGeneratorConfig.FuzGeneratorOption);
        var audioEncoderConfig = configValues.TryGet(LipGeneratorConfig.AudioEncoderOption);

        if (lipGeneratorConfig is null || fuzGeneratorConfig is null) {
            _logger.Here().Error("No lip generator or lip fuzer integration selected");
            return;
        }

        if (dataSource.Path is null || !_fileSystem.Directory.Exists(dataSource.Path)) {
            _logger.Here().Error("Data source path '{Path}' does not exist", dataSource.Path ?? "(null)");
            return;
        }

        var selectedFilePaths = MultiFilePicker.GetSelectedFilePaths();
        Func<string, bool>? fileFilter = selectedFilePaths is null
            ? null
            : FileFilter;

        IsGenerating = true;
        ProgressValue = 0;
        ProgressText = "Initializing...";

        Task.Run(async () => {
                await _lipFileGenerator.Run(
                    dataSource,
                    CleanupFiles,
                    lipGeneratorConfig,
                    fuzGeneratorConfig,
                    audioEncoderConfig,
                    ParallelizationDegree,
                    (value, text) => {
                        ProgressValue = value;
                        ProgressText = text;
                    },
                    fileFilter);

                ProgressText = "Completed!";
                IsGenerating = false;
            })
            .FireAndForget(e => {
                _logger.Here().Error(e, "Error generating lips: {Message}", e.Message);
                ProgressText = $"Error: {e.Message}";
                IsGenerating = false;
            });

        bool FileFilter(string filePath) {
            // Any file path that matches a selected file path (ignoring extension) is included
            return SkyrimSoundAssetType.Instance.FileExtensions.Except([".fuz"])
                .Select(ext => _fileSystem.Path.ChangeExtension(filePath, ext))
                .Any(path => selectedFilePaths.Any(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase)));
        }
    }

    private static bool IsVoiceFile(DataSourceFileLink fileLink) {
        var extension = fileLink.FileSystem.Path.GetExtension(fileLink.DataRelativePath.Path);
        return SkyrimSoundAssetType.Instance.FileExtensions.Except([".fuz"]).Contains(extension, StringComparer.OrdinalIgnoreCase);
    }

    private IEnumerable<MultiFilePickerEntry> EnumerateVoiceFileEntries(IDataSource? dataSource) {
        if (dataSource?.Path is null || !_fileSystem.Directory.Exists(dataSource.Path)) return [];

        var path = dataSource.FileSystem.Path;
        var rootPath = path.Combine(SkyrimSoundAssetType.Instance.BaseFolder, "Voice");
        var rootLink = new DataSourceDirectoryLink(dataSource, rootPath);

        return rootLink.EnumerateFileLinks(true)
            .Where(IsVoiceFile)
            .Select(fileLink => {
                var relativePath = fileLink.DataRelativePath.Path;
                var parentDirectory = path.GetDirectoryName(path.GetRelativePath(rootPath, relativePath));
                return new MultiFilePickerEntry(
                    relativePath,
                    fileLink.Name,
                    string.IsNullOrEmpty(parentDirectory) ? null : parentDirectory);
            });
    }

    private string? GetWatchedVoiceDirectory(IDataSource? dataSource) {
        if (dataSource?.Path is null || !_fileSystem.Directory.Exists(dataSource.Path)) return null;

        return dataSource.FileSystem.Path.Combine(dataSource.Path, SkyrimSoundAssetType.Instance.BaseFolder, "Voice");
    }
}
