using System.Buffers.Binary;
using System.IO.Abstractions;
using System.Text;
using Mutagen.Bethesda.Plugins;
using Serilog;
namespace CreationEditor.Services.Opal;

/// <summary>
/// Parses OPAL .opl files.
/// The format starts with a version and declared entry count, followed by entries containing a length-prefixed EditorID, a null terminator, a FormID and a fixed 44-byte placement payload.
/// The declared entry count is not reliable and some files contain stray bytes between entries, so the reader scans for the next plausible entry when the current position is invalid.
/// </summary>
public sealed class OplFileReader(IFileSystem fileSystem, ILogger logger) : IOplFileReader {
    private const int HeaderSize = 8;
    private const int EntryTrailerSize = 48;
    private const int MaxEditorIdLength = 512;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public OplFile Read(string filePath) {
        using var stream = fileSystem.File.OpenRead(filePath);
        return Read(stream);
    }

    public OplFile Read(Stream stream) {
        using var memoryStream = new MemoryStream();
        stream.CopyTo(memoryStream);
        return Read(memoryStream.ToArray());
    }

    private OplFile Read(byte[] data) {
        if (data.Length < HeaderSize) {
            logger.Here().Warning("OPL file is too short to contain a header ({Length} bytes)", data.Length);
            return OplFile.Empty;
        }

        var version = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(0, sizeof(uint)));
        var declaredEntryCount = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(sizeof(uint), sizeof(uint)));
        var entries = new List<OplEntry>();
        var index = HeaderSize;
        var resyncCount = 0;

        while (index < data.Length) {
            if (TryReadEntry(data, index, out var entry, out var nextIndex)) {
                entries.Add(entry);
                index = nextIndex;
                continue;
            }

            var resynced = false;
            for (var candidate = index + 1; candidate < data.Length; candidate++) {
                if (!TryReadEntry(data, candidate, out entry, out nextIndex)) continue;

                resyncCount++;
                entries.Add(entry);
                index = nextIndex;
                resynced = true;
                break;
            }

            if (!resynced) break;
        }

        if (resyncCount > 0) {
            logger.Here().Debug("OPL file contained {ResyncCount} invalid sections while parsing {EntryCount} entries", resyncCount, entries.Count);
        }

        return new OplFile(version, declaredEntryCount, entries);
    }

    private static bool TryReadEntry(byte[] data, int index, out OplEntry entry, out int nextIndex) {
        entry = null!;
        nextIndex = index;

        if (index + sizeof(uint) > data.Length) return false;

        var editorIdLength = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(index, sizeof(uint)));
        if (editorIdLength is 0 or > MaxEditorIdLength) return false;

        var editorIdStart = index + sizeof(uint);
        var terminatorIndex = editorIdStart + (int) editorIdLength;
        var entryEnd = terminatorIndex + 1 + EntryTrailerSize;
        if (entryEnd > data.Length) return false;

        var editorIdBytes = data.AsSpan(editorIdStart, (int) editorIdLength);
        if (!IsValidEditorId(editorIdBytes)) return false;
        if (data[terminatorIndex] != 0) return false;

        string editorId;
        try {
            editorId = StrictUtf8.GetString(editorIdBytes);
        } catch (DecoderFallbackException) {
            return false;
        }

        var formId = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(terminatorIndex + 1, sizeof(uint)));
        entry = new OplEntry(editorId, new FormID(formId));
        nextIndex = entryEnd;
        return true;
    }

    private static bool IsValidEditorId(ReadOnlySpan<byte> bytes) {
        foreach (var b in bytes) {
            if (b is < 0x20 or 0x7F) return false;
        }

        return true;
    }
}
