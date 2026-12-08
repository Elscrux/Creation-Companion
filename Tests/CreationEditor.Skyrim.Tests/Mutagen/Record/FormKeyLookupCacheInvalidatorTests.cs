using CreationEditor.Services.Environment;
using CreationEditor.Services.Mutagen.Record;
using CreationEditor.Skyrim.Tests.AutoData;
using Mutagen.Bethesda.Skyrim;
namespace CreationEditor.Skyrim.Tests.Mutagen.Record;

public sealed class FormKeyLookupCacheInvalidatorTests {
    [Theory] [CreationEditorAutoData]
    public void RecordCreated_InvalidatesCache(
        IRecordController recordController,
        IEditorEnvironment editorEnvironment) {
        var invalidator = new FormKeyLookupCacheInvalidator(recordController);
        invalidator.PreStartup();

        var before = FormKeyLookupCache.GetIdentifiers(editorEnvironment.LinkCache, [typeof(IArmorGetter)]);
        Assert.Empty(before);

        recordController.CreateRecord<Armor, IArmorGetter>();

        var after = FormKeyLookupCache.GetIdentifiers(editorEnvironment.LinkCache, [typeof(IArmorGetter)]);
        Assert.Single(after);
    }

    [Theory] [CreationEditorAutoData]
    public void EditorIDChange_InvalidatesCache(
        IRecordController recordController,
        IEditorEnvironment editorEnvironment) {
        var invalidator = new FormKeyLookupCacheInvalidator(recordController);
        invalidator.PreStartup();

        var armor = recordController.CreateRecord<Armor, IArmorGetter>();
        armor.EditorID = "OldEditorID";
        var before = FormKeyLookupCache.GetIdentifiers(editorEnvironment.LinkCache, [typeof(IArmorGetter)]);
        Assert.Contains(before, ident => ident.EditorID == "OldEditorID");

        recordController.RegisterUpdate(armor, () => armor.EditorID = "NewEditorID");

        var after = FormKeyLookupCache.GetIdentifiers(editorEnvironment.LinkCache, [typeof(IArmorGetter)]);
        Assert.Contains(after, ident => ident.EditorID == "NewEditorID");
        Assert.DoesNotContain(after, ident => ident.EditorID == "OldEditorID");
    }

    [Theory] [CreationEditorAutoData]
    public void NonIdentifierChange_DoesNotInvalidateCache(
        IRecordController recordController,
        IEditorEnvironment editorEnvironment) {
        var invalidator = new FormKeyLookupCacheInvalidator(recordController);
        invalidator.PreStartup();

        var armor = recordController.CreateRecord<Armor, IArmorGetter>();
        var before = FormKeyLookupCache.GetIdentifiers(editorEnvironment.LinkCache, [typeof(IArmorGetter)]);

        recordController.RegisterUpdate(armor, () => armor.Name = "SomeName");

        // Changes that do not affect identifiers must not trigger a rebuild
        var after = FormKeyLookupCache.GetIdentifiers(editorEnvironment.LinkCache, [typeof(IArmorGetter)]);
        Assert.Same(before, after);
    }

    [Theory] [CreationEditorAutoData]
    public void RecordDeleted_InvalidatesCache(
        IRecordController recordController,
        IEditorEnvironment editorEnvironment) {
        var invalidator = new FormKeyLookupCacheInvalidator(recordController);
        invalidator.PreStartup();

        var armor = recordController.CreateRecord<Armor, IArmorGetter>();
        armor.EditorID = "DeletedArmor";
        var before = FormKeyLookupCache.GetIdentifiers(editorEnvironment.LinkCache, [typeof(IArmorGetter)]);
        Assert.Single(before);

        recordController.DeleteRecord<Armor, IArmorGetter>(armor);

        // The deleted override stays in the mod and is still enumerated by the link cache,
        // but the cached index must be rebuilt instead of serving the stale array
        var after = FormKeyLookupCache.GetIdentifiers(editorEnvironment.LinkCache, [typeof(IArmorGetter)]);
        Assert.NotSame(before, after);
        Assert.Contains(after, ident => ident.FormKey == armor.FormKey);
    }

    [Theory] [CreationEditorAutoData]
    public void LinkCacheSwap_RebuildsIndex(
        IRecordController recordController,
        IEditorEnvironment editorEnvironment) {
        var invalidator = new FormKeyLookupCacheInvalidator(recordController);
        invalidator.PreStartup();

        recordController.CreateRecord<Armor, IArmorGetter>();
        var before = FormKeyLookupCache.GetIdentifiers(editorEnvironment.LinkCache, [typeof(IArmorGetter)]);
        Assert.Single(before);

        // Rebuilding the editor environment creates a new link cache instance, which must not reuse the old index
        editorEnvironment.Update(updater => updater.Build());

        var after = FormKeyLookupCache.GetIdentifiers(editorEnvironment.LinkCache, [typeof(IArmorGetter)]);
        Assert.NotSame(before, after);
        Assert.Single(after);
    }
}
