using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.Subrecord;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Strings;
using Xunit;
namespace CreationEditor.Skyrim.Avalonia.Tests.Models.Record.Editor;

/// <summary>
/// Roundtrips a faction through the editable layer into binary and back,
/// so saving never spills subrecords or values that the record did not carry.
/// </summary>
public sealed class EditableFactionRoundtripTests {
    private static SkyrimMod CreateMod() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        mod.Factions.Add(new Faction(mod) {
            EditorID = "TestFaction",
            Name = new TranslatedString(Language.English, "Test Faction"),
            Flags = Faction.FactionFlag.Vendor | Faction.FactionFlag.TrackCrime,
            CrimeValues = new CrimeValues {
                Arrest = true,
                Murder = 1000,
                StealMult = 0.5f,
            },
            VendorValues = new VendorValues {
                Radius = 512,
                StartHour = 8,
                EndHour = 20,
            },
            VendorBuySellList = new FormLinkNullable<IFormListGetter>(FormKey.Factory("000801:TestMod.esp")),
            VendorLocation = new LocationTargetRadius {
                Target = new LocationCell { Link = new FormLink<ICellGetter>(FormKey.Factory("000802:TestMod.esp")) },
                Radius = 256,
            },
            Ranks = [
                new Rank {
                    Number = 0,
                    Title = new GenderedItem<TranslatedString?>("Male0", "Female0"),
                    Insignia = "Alpha",
                },
                new Rank { Number = 1, Insignia = "Beta" },
            ],
            Conditions = [
                new ConditionFloat {
                    Data = new GetIsIDConditionData(),
                    CompareOperator = CompareOperator.EqualTo,
                    ComparisonValue = 1,
                },
            ],
        });
        return mod;
    }

    private static byte[] Write(SkyrimMod mod) {
        using var stream = new MemoryStream();
        mod.WriteToBinary(stream);
        return stream.ToArray();
    }

    private static SkyrimMod Import(byte[] bytes) {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.esp");
        try {
            File.WriteAllBytes(path, bytes);
            return SkyrimMod.CreateFromBinary(new ModPath(ModKey.FromName(Path.GetFileName(path), ModType.Plugin), path), SkyrimRelease.SkyrimSE);
        } finally {
            File.Delete(path);
        }
    }

    [Fact]
    public void Roundtrip_KeepsRecordsUnchanged() {
        var mod = CreateMod();
        var bytes = Write(mod);

        var imported = Import(bytes);

        Assert.Equal(bytes, Write(imported));
    }

    [Fact]
    public void CopyTo_KeepsRecordUnchanged() {
        var mod = CreateMod();
        var original = Write(mod);

        var faction = mod.Factions.Single();
        var editable = new EditableFaction(faction);
        editable.CopyTo(faction);

        Assert.Equal(original, Write(mod));
    }

    [Fact]
    public void CopyTo_AfterEditAndUndo_KeepsRecordUnchanged() {
        var mod = CreateMod();
        var original = Write(mod);

        var faction = mod.Factions.Single();
        var editable = new EditableFaction(faction);
        var journal = new EditJournal();
        journal.Attach(editable);

        editable.NameStr = "Changed";
        editable.Ranks[0].MaleTitle = "Changed";
        editable.Ranks.Add(new EditableRank { Insignia = "New" });
        editable.VendorValues.Radius = 100;
        editable.CrimeValues.Murder = 500;
        editable.Conditions[0].FloatValue = 42;

        while (journal.CanUndo) {
            journal.Undo();
        }

        editable.CopyTo(faction);

        Assert.Equal(original, Write(mod));
    }
}
