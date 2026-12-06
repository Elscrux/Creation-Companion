using System.IO.Abstractions;
using CreationEditor.Services.Config;
using CreationEditor.Services.Config.Options;
using CreationEditor.Services.Integrations.Sources.GitHub;
using Serilog;
namespace CreationEditor.Services.Integrations.Havok;

public sealed class SerdeHkxRegistrationConfig : IConfigDefinition {
    public static FileConfigOption ToolPathOption { get; } = new(
        "hkxc Path",
        "Path to the serde-hkx (hkxc) executable");

    public IReadOnlyList<IConfigOption> Options { get; } = [
        ToolPathOption,
    ];
}

public sealed class SerdeHkxConfig : IHavokXmlConverterConfig {
    public static EnumConfigOption BinaryFormat { get; } = new(
        "Binary Format",
        typeof(HavokBinaryFormat),
        "Havok binary format to write when converting to .hkx (Win32 for Skyrim LE, Amd64 for Skyrim SE)",
        HavokBinaryFormat.Win32);

    public IReadOnlyList<IConfigOption> Options { get; } = [
        BinaryFormat,
    ];
}

/// <summary>
/// Integration for converting .hkx files to XML and back using the serde-hkx (hkxc) command line tool.
/// </summary>
public sealed class SerdeHkx(
    IFileSystem fileSystem,
    ILogger logger,
    ConfigValues registrationConfigValues) : IHavokXmlConverter {
    private const string XmlSaveFormat = "xml";

    public static IntegrationDescriptor StaticDescriptor { get; } = new(
        new Guid("9f3a5c2e-8d47-4b61-a0e9-3c7f1d5b8a24"),
        "serde-hkx",
        "Converts .hkx files to XML and back using the serde-hkx (hkxc) command line tool.",
        "Havok XML Converter",
        typeof(IHavokXmlConverter),
        new SerdeHkxRegistrationConfig(),
        new SerdeHkxConfig(),
        [
            new GitHubIntegrationSourceDescriptor {
                Owner = "SARDONYX-sard",
                Repo = "serde-hkx",
                WindowsAssetNamePattern = "serde-hkx-cli-x86_64-pc-windows-msvc.zip",
                LinuxAssetNamePattern = "serde-hkx-cli-x86_64-unknown-linux-gnu.tar.gz",
                MacOSAssetNamePattern = "serde-hkx-cli-aarch64-apple-darwin.tar.gz",
            },
        ]
    );

    public IntegrationDescriptor Descriptor => StaticDescriptor;

    public async Task<IntegrationRunResult> HkxToXml(
        string inputPath,
        string outputPath,
        ConfigValues config,
        CancellationToken token) => await Convert(inputPath, outputPath, XmlSaveFormat, token);

    public async Task<IntegrationRunResult> XmlToHkx(
        string inputPath,
        string outputPath,
        ConfigValues config,
        CancellationToken token) => await Convert(inputPath, outputPath, GetBinarySaveFormat(config), token);

    public async Task<IntegrationRunResult> HkxToHkx(
        string inputPath,
        string outputPath,
        ConfigValues config,
        CancellationToken token) => await Convert(inputPath, outputPath, GetBinarySaveFormat(config), token);

    private static string GetBinarySaveFormat(ConfigValues config) {
        var binaryFormat = config.Get<HavokBinaryFormat>(SerdeHkxConfig.BinaryFormat);
        return binaryFormat switch {
            HavokBinaryFormat.Win32 => "win32",
            HavokBinaryFormat.Amd64 => "amd64",
            _ => throw new ArgumentOutOfRangeException($"Unsupported binary format: {binaryFormat}"),
        };
    }

    private async Task<IntegrationRunResult> Convert(string inputPath, string outputPath, string saveFormat, CancellationToken token) {
        var toolPath = registrationConfigValues.Get(SerdeHkxRegistrationConfig.ToolPathOption);
        if (toolPath.IsNullOrEmpty() || !fileSystem.File.Exists(toolPath)) {
            return new IntegrationRunResult(false, $"hkxc executable not found at: {toolPath}");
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
                $"convert -i \"{inputPath}\" -o \"{outputPath}\" -v {saveFormat} --stdout",
                token,
                fileSystem.Path.GetDirectoryName(toolPath));

            if (exitCode != 0 || !fileSystem.File.Exists(outputPath)) {
                logger.Here().Error(
                    "hkxc conversion of {Input} to {OutputPath} failed with exit code {ExitCode}\nOutput: {Output}\nError: {Error}",
                    inputPath,
                    outputPath,
                    exitCode,
                    output,
                    error);
                return new IntegrationRunResult(false, $"hkxc conversion failed with exit code {exitCode}: {output}\n{error}");
            }

            logger.Here().Verbose("Converted {Input} to {Output} with hkxc", inputPath, outputPath);
            return new IntegrationRunResult(true, "Conversion with hkxc succeeded.");
        } catch (OperationCanceledException e) {
            logger.Here().Warning(e, "hkxc conversion was cancelled: {Input}", inputPath);
            return new IntegrationRunResult(false, "hkxc conversion was cancelled.");
        } catch (Exception e) {
            logger.Here().Error(e, "Failed to convert {Input} with hkxc", inputPath);
            return new IntegrationRunResult(false, $"Failed to convert with hkxc: {e.Message}");
        }
    }
}
