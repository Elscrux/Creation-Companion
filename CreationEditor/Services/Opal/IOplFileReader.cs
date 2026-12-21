namespace CreationEditor.Services.Opal;

/// <summary>
/// Reads OPAL .opl files.
/// </summary>
public interface IOplFileReader {
    /// <summary>
    /// Reads an OPL file from disk.
    /// </summary>
    /// <param name="filePath">Full path to the .opl file</param>
    /// <returns>Parsed OPL file</returns>
    OplFile Read(string filePath);

    /// <summary>
    /// Reads an OPL file from a stream.
    /// </summary>
    /// <param name="stream">Stream containing the .opl file</param>
    /// <returns>Parsed OPL file</returns>
    OplFile Read(Stream stream);
}
