namespace CreationEditor.Services.Opal;

/// <summary>
/// Parsed contents of an OPAL .opl file.
/// </summary>
/// <param name="Version">File format version from the header</param>
/// <param name="DeclaredEntryCount">Entry count declared in the header, which may not match the actual entries</param>
/// <param name="Entries">Parsed entries in file order</param>
public sealed record OplFile(
    uint Version,
    uint DeclaredEntryCount,
    IReadOnlyList<OplEntry> Entries) {
    public static OplFile Empty { get; } = new(0, 0, []);
}
