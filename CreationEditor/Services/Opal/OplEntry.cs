using Mutagen.Bethesda.Plugins;
namespace CreationEditor.Services.Opal;

/// <summary>
/// One record entry in an OPAL .opl file.
/// </summary>
/// <param name="EditorId">EditorID of the referenced record</param>
/// <param name="FormId">Raw FormID as stored in the OPL file</param>
public sealed record OplEntry(string EditorId, FormID FormId);
