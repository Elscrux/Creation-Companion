using System.IO.Abstractions.TestingHelpers;
using System.Text;
using CreationEditor.Services.Opal;
using Mutagen.Bethesda.Plugins;
using Serilog.Core;
namespace CreationEditor.Skyrim.Tests.Opal;

public sealed class OplFileReaderTests {
    private static OplFileReader CreateReader(MockFileSystem? fileSystem = null) => new(fileSystem ?? new MockFileSystem(), Logger.None);

    private static void WriteEntry(BinaryWriter writer, string editorId, uint formId) {
        var editorIdBytes = Encoding.UTF8.GetBytes(editorId);
        writer.Write((uint) editorIdBytes.Length);
        writer.Write(editorIdBytes);
        writer.Write((byte) 0);
        writer.Write(formId);
        writer.Write(new byte[44]);
    }

    private static byte[] CreateFile(uint version, uint declaredCount, params (string EditorId, uint FormId)[] entries) {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
        writer.Write(version);
        writer.Write(declaredCount);
        foreach (var (editorId, formId) in entries) {
            WriteEntry(writer, editorId, formId);
        }
        writer.Flush();
        return stream.ToArray();
    }

    [Fact]
    public void Read_MultipleEntries_ParsesEditorIdsAndFormIds() {
        var reader = CreateReader();
        var data = CreateFile(0,
            2,
            ("CYRClothesChildTurquoise", 0x061BD172),
            ("Rock - Pile04 GoldCoastDirt01", 0x03061B6B));

        using var stream = new MemoryStream(data);
        var oplFile = reader.Read(stream);

        Assert.Equal(0u, oplFile.Version);
        Assert.Equal(2u, oplFile.DeclaredEntryCount);
        Assert.Collection(oplFile.Entries,
            entry => {
                Assert.Equal("CYRClothesChildTurquoise", entry.EditorId);
                Assert.Equal(new FormID(0x061BD172u), entry.FormId);
            },
            entry => {
                Assert.Equal("Rock - Pile04 GoldCoastDirt01", entry.EditorId);
                Assert.Equal(new FormID(0x03061B6Bu), entry.FormId);
            });
    }

    [Fact]
    public void Read_HeaderCountMismatchAndStrayBytes_Resynchronizes() {
        var reader = CreateReader();
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
        writer.Write(0u);
        writer.Write(1u);
        WriteEntry(writer, "First", 0x01000001);
        writer.Write(new byte[] { 0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77 });
        WriteEntry(writer, "Second", 0x02000002);
        WriteEntry(writer, "Third", 0x03000003);
        writer.Flush();

        stream.Position = 0;
        var oplFile = reader.Read(stream);

        Assert.Equal(1u, oplFile.DeclaredEntryCount);
        Assert.Equal(["First", "Second", "Third"], oplFile.Entries.Select(x => x.EditorId));
        Assert.Equal(
            [new FormID(0x01000001u), new FormID(0x02000002u), new FormID(0x03000003u)],
            oplFile.Entries.Select(x => x.FormId));
    }

    [Fact]
    public void Read_HeaderTooShort_ReturnsEmpty() {
        var reader = CreateReader();

        using var stream = new MemoryStream([0x00, 0x01]);
        var oplFile = reader.Read(stream);

        Assert.Empty(oplFile.Entries);
    }

    [Fact]
    public void Read_TruncatedEntry_ReturnsPreviouslyParsedEntries() {
        var reader = CreateReader();
        var validData = CreateFile(0,
            2,
            ("Valid", 0x01000001),
            ("Truncated", 0x02000002));
        var truncatedData = validData[..^10];

        using var stream = new MemoryStream(truncatedData);
        var oplFile = reader.Read(stream);

        var entry = Assert.Single(oplFile.Entries);
        Assert.Equal("Valid", entry.EditorId);
        Assert.Equal(new FormID(0x01000001u), entry.FormId);
    }

    [Fact]
    public void Read_FilePath_ReadsFileSystem() {
        var fileSystem = new MockFileSystem();
        var data = CreateFile(0, 1, ("FromFile", 0x01000001));
        const string filePath = @"C:\OPAL\Test.opl";
        fileSystem.AddDirectory(@"C:\OPAL");
        fileSystem.File.WriteAllBytes(filePath, data);
        var reader = CreateReader(fileSystem);

        var oplFile = reader.Read(filePath);

        var entry = Assert.Single(oplFile.Entries);
        Assert.Equal("FromFile", entry.EditorId);
        Assert.Equal(new FormID(0x01000001u), entry.FormId);
    }
}
