using CreationEditor.Services.Config;
using CreationEditor.Services.Config.Options;
namespace CreationEditor.Services.Integrations.Havok;

/// <summary>
/// Binary Havok formats converters can write, e.g. 32-bit (Win32) for Skyrim LE and 64-bit (Amd64)
/// for Skyrim SE.
/// </summary>
public enum HavokBinaryFormat {
    Win32,
    Amd64,
}

/// <summary>
/// Runtime configuration for Havok XML converter integrations. Requires the target binary format
/// option so converters can validate the requested output format.
/// </summary>
public interface IHavokXmlConverterConfig : IConfigDefinition {
    /// <summary>Target binary Havok format the converter writes when converting to .hkx.</summary>
    static abstract EnumConfigOption BinaryFormat { get; }
}

/// <summary>
/// Integration capability for converting Havok pack files between the binary .hkx format and
/// its XML representation.
/// </summary>
public interface IHavokXmlConverter : IIntegration {
    /// <summary>
    /// Converts a binary .hkx file to its XML representation.
    /// </summary>
    /// <param name="inputPath">Path to the source .hkx file</param>
    /// <param name="outputPath">Path the XML file is written to</param>
    /// <param name="config">Runtime configuration for the conversion</param>
    /// <param name="token">Cancellation token</param>
    Task<IntegrationRunResult> HkxToXml(
        string inputPath,
        string outputPath,
        ConfigValues config,
        CancellationToken token);

    /// <summary>
    /// Converts an XML Havok pack file back to the binary .hkx format.
    /// </summary>
    /// <param name="inputPath">Path to the source XML file</param>
    /// <param name="outputPath">Path the .hkx file is written to</param>
    /// <param name="config">Runtime configuration for the conversion</param>
    /// <param name="token">Cancellation token</param>
    Task<IntegrationRunResult> XmlToHkx(
        string inputPath,
        string outputPath,
        ConfigValues config,
        CancellationToken token);

    /// <summary>
    /// Converts a binary .hkx file to another binary .hkx format (e.g. 32-bit to 64-bit).
    /// </summary>
    /// <param name="inputPath">Path to the source .hkx file</param>
    /// <param name="outputPath">Path the .hkx file is written to</param>
    /// <param name="config">Runtime configuration for the conversion</param>
    /// <param name="token">Cancellation token</param>
    Task<IntegrationRunResult> HkxToHkx(
        string inputPath,
        string outputPath,
        ConfigValues config,
        CancellationToken token);
}
