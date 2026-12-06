using System.IO.Abstractions;
using CreationEditor.Services.Config;
using CreationEditor.Services.Config.Options;
using CreationEditor.Services.Integrations.Sources.NexusMods;
using Serilog;
namespace CreationEditor.Services.Integrations.Havok;

public sealed class HavokCmdRegistrationConfig : IConfigDefinition {
    public static FileConfigOption ToolPathOption { get; } = new(
        "hkxcmd Path",
        "Path to the hkxcmd executable");

    public IReadOnlyList<IConfigOption> Options { get; } = [
        ToolPathOption,
    ];
}

public sealed class HavokCmdConfig : IHavokXmlConverterConfig {
    public static EnumConfigOption BinaryFormat { get; } = new(
        "Binary Format",
        typeof(HavokBinaryFormat),
        "Havok binary format to write when converting to .hkx. hkxcmd only supports Win32 (Skyrim LE)",
        HavokBinaryFormat.Win32);

    public IReadOnlyList<IConfigOption> Options { get; } = [
        BinaryFormat,
    ];
}

/// <summary>
/// Integration for converting .hkx files to XML and back using the hkxcmd command line tool.
/// The conversion targets the Skyrim LE Havok format by default.
/// </summary>
public sealed class HavokCmdXmlConverter(
    IFileSystem fileSystem,
    ILogger logger,
    ConfigValues registrationConfigValues) : IHavokXmlConverter {
    private const string XmlSaveFormat = "XML";
    private const string BinarySaveFormat = "WIN32";

    public static IntegrationDescriptor StaticDescriptor { get; } = new(
        new Guid("c4a9d1e7-52b3-4f68-8e19-7a3c6d0b2f45"),
        "hkxcmd",
        "Converts .hkx files to XML and back using the hkxcmd command line tool.",
        "Havok XML Converter",
        typeof(IHavokXmlConverter),
        new HavokCmdRegistrationConfig(),
        new HavokCmdConfig(),
        [
            new NexusModsIntegrationSourceDescriptor {
                GameId = "skyrim",
                ModId = 1797,
            },
        ]
    );

    public IntegrationDescriptor Descriptor => StaticDescriptor;

    public async Task<IntegrationRunResult> HkxToXml(
        string inputPath,
        string outputPath,
        ConfigValues config,
        CancellationToken token) => await Convert(inputPath, outputPath, XmlSaveFormat, token);

    public Task<IntegrationRunResult> HkxToHkx(
        string inputPath,
        string outputPath,
        ConfigValues config,
        CancellationToken token) => Task.FromResult(new IntegrationRunResult(false, "hkxcmd does not support direct .hkx to .hkx conversion."));

    public async Task<IntegrationRunResult> XmlToHkx(
        string inputPath,
        string outputPath,
        ConfigValues config,
        CancellationToken token) {
        var binaryFormat = config.Get<HavokBinaryFormat>(HavokCmdConfig.BinaryFormat);
        if (binaryFormat != HavokBinaryFormat.Win32) {
            return new IntegrationRunResult(false, $"hkxcmd only supports the Win32 (Skyrim LE) binary format, requested: {binaryFormat}");
        }

        return await Convert(inputPath, outputPath, BinarySaveFormat, token);
    }

    private async Task<IntegrationRunResult> Convert(string inputPath, string outputPath, string saveFormat, CancellationToken token) {
        var toolPath = registrationConfigValues.Get(HavokCmdRegistrationConfig.ToolPathOption);
        if (toolPath.IsNullOrEmpty() || !fileSystem.File.Exists(toolPath)) {
            return new IntegrationRunResult(false, $"hkxcmd executable not found at: {toolPath}");
        }

        if (!fileSystem.File.Exists(inputPath)) {
            return new IntegrationRunResult(false, $"Input file not found at: {inputPath}");
        }

        var outputDirectory = fileSystem.Path.GetDirectoryName(outputPath);
        if (!outputDirectory.IsNullOrEmpty()) {
            fileSystem.Directory.CreateDirectory(outputDirectory);
        }

        try {
            var (exitCode, output, error) = await ProcessRunner.RunProcessAsync(
                toolPath,
                $"convert -v:{saveFormat} \"{inputPath}\" \"{outputPath}\"",
                token,
                fileSystem.Path.GetDirectoryName(toolPath));

            if (exitCode != 0 || !fileSystem.File.Exists(outputPath)) {
                logger.Here().Error(
                    "hkxcmd conversion of {Input} to {OutputPath} failed with exit code {ExitCode}\nOutput: {Output}\nError: {Error}",
                    inputPath,
                    outputPath,
                    exitCode,
                    output,
                    error);
                return new IntegrationRunResult(false, $"hkxcmd conversion failed with exit code {exitCode}: {output}\n{error}");
            }

            logger.Here().Verbose("Converted {Input} to {Output} with hkxcmd", inputPath, outputPath);
            return new IntegrationRunResult(true, "Conversion with hkxcmd succeeded.");
        } catch (OperationCanceledException e) {
            logger.Here().Warning(e, "hkxcmd conversion was cancelled: {Input}", inputPath);
            return new IntegrationRunResult(false, "hkxcmd conversion was cancelled.");
        } catch (Exception e) {
            logger.Here().Error(e, "Failed to convert {Input} with hkxcmd", inputPath);
            return new IntegrationRunResult(false, $"Failed to convert with hkxcmd: {e.Message}");
        }
    }
}
