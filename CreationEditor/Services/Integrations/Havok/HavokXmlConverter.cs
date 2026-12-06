using System.IO.Abstractions;
using CreationEditor.Services.Config;
using CreationEditor.Services.Config.Options;
using HKX2;
using Serilog;
namespace CreationEditor.Services.Integrations.Havok;

public sealed class HavokXmlConverterConfig : IHavokXmlConverterConfig {
    public static EnumConfigOption BinaryFormat { get; } = new(
        "Binary Format",
        typeof(HavokBinaryFormat),
        "Havok binary format to write when converting to .hkx. The HKX2 converter only supports Amd64 (Skyrim SE)",
        HavokBinaryFormat.Amd64);

    public IReadOnlyList<IConfigOption> Options { get; } = [
        BinaryFormat,
    ];
}

/// <summary>
/// Integration for converting .hkx files to xml and back using the HKX2 library.
/// The conversion targets the Skyrim SE Havok format.
/// </summary>
public sealed class HavokXmlConverter(IFileSystem fileSystem, ILogger logger) : IHavokXmlConverter {
    public static IntegrationDescriptor StaticDescriptor { get; } = new(
        new Guid("b7e2c9d4-3f61-4a58-9c07-2d8e5f1a6b93"),
        "HKX2 XML Converter",
        "Converts .hkx files to xml and back using the HKX2 library.",
        "Havok XML Converter",
        typeof(IHavokXmlConverter),
        null,
        new HavokXmlConverterConfig(),
        []);

    public IntegrationDescriptor Descriptor => StaticDescriptor;

    public Task<IntegrationRunResult> HkxToXml(
        string inputPath,
        string outputPath,
        ConfigValues config,
        CancellationToken token) {
        return Task.Run(() => {
                try {
                    var inputValidation = ValidateInput(inputPath, ".hkx");
                    if (inputValidation is not null) return inputValidation;

                    EnsureOutputDirectoryExist(outputPath);

                    var header = HKXHeader.SkyrimSE();
                    IHavokObject rootObject;
                    using (var inputStream = fileSystem.File.OpenRead(inputPath)) {
                        rootObject = new PackFileDeserializer().Deserialize(new BinaryReaderEx(inputStream));
                    }

                    using (var outputStream = fileSystem.File.Create(outputPath)) {
                        new XmlSerializer().Serialize(rootObject, header, outputStream);
                    }

                    logger.Here().Verbose("Converted {Input} to xml at {Output}", inputPath, outputPath);
                    return new IntegrationRunResult(true, "Converted .hkx to XML.");
                } catch (OperationCanceledException e) {
                    logger.Here().Warning(e, "hkx to xml conversion was cancelled: {Input}", inputPath);
                    return new IntegrationRunResult(false, "hkx to xml conversion was cancelled.");
                } catch (Exception e) {
                    logger.Here().Error(e, "Failed to convert {Input} to XML", inputPath);
                    return new IntegrationRunResult(false, $"Failed to convert .hkx to XML: {e.Message}");
                }
            },
            token);
    }

    public Task<IntegrationRunResult> HkxToHkx(
        string inputPath,
        string outputPath,
        ConfigValues config,
        CancellationToken token) => Task.FromResult(new IntegrationRunResult(false, "The HKX2 XML Converter does not support direct .hkx to .hkx conversion."));

    public Task<IntegrationRunResult> XmlToHkx(
        string inputPath,
        string outputPath,
        ConfigValues config,
        CancellationToken token) {
        var binaryFormat = config.Get<HavokBinaryFormat>(HavokXmlConverterConfig.BinaryFormat);
        if (binaryFormat != HavokBinaryFormat.Amd64) {
            return Task.FromResult(
                new IntegrationRunResult(false, $"The HKX2 XML Converter only supports the Amd64 (Skyrim SE) binary format, requested: {binaryFormat}"));
        }

        return Task.Run(() => {
                try {
                    var inputValidation = ValidateInput(inputPath, ".xml");
                    if (inputValidation is not null) return inputValidation;

                    EnsureOutputDirectoryExist(outputPath);

                    var header = HKXHeader.SkyrimSE();
                    IHavokObject rootObject;
                    using (var inputStream = fileSystem.File.OpenRead(inputPath)) {
                        rootObject = new XmlDeserializer().Deserialize(inputStream, header);
                    }

                    using (var outputStream = fileSystem.File.Create(outputPath)) {
                        new PackFileSerializer().Serialize(rootObject, new BinaryWriterEx(outputStream), header);
                    }

                    logger.Here().Verbose("Converted {Input} to .hkx at {Output}", inputPath, outputPath);
                    return new IntegrationRunResult(true, "Converted xml to .hkx.");
                } catch (OperationCanceledException e) {
                    logger.Here().Warning(e, "XML to hkx conversion was cancelled: {Input}", inputPath);
                    return new IntegrationRunResult(false, "XML to hkx conversion was cancelled.");
                } catch (Exception e) {
                    logger.Here().Error(e, "Failed to convert {Input} to .hkx", inputPath);
                    return new IntegrationRunResult(false, $"Failed to convert xml to .hkx: {e.Message}");
                }
            },
            token);
    }

    private IntegrationRunResult? ValidateInput(string inputPath, string expectedExtension) {
        if (inputPath.IsNullOrWhiteSpace() || !fileSystem.File.Exists(inputPath)) {
            return new IntegrationRunResult(false, $"Input file not found at: {inputPath}");
        }

        if (!fileSystem.Path.GetExtension(inputPath).Equals(expectedExtension, StringComparison.OrdinalIgnoreCase)) {
            return new IntegrationRunResult(false, $"Input file must have a {expectedExtension} extension: {inputPath}");
        }

        return null;
    }

    private void EnsureOutputDirectoryExist(string outputPath) {
        var outputDirectory = fileSystem.Path.GetDirectoryName(outputPath);
        if (outputDirectory.IsNullOrEmpty()) return;

        fileSystem.Directory.CreateDirectory(outputDirectory);
    }
}
