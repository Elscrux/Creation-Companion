using CreationEditor.Services.Mutagen.Record;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
namespace CreationEditor.Skyrim.Tests.Mutagen.Record;

public sealed class FormKeyLookupCacheTests {
    private static SkyrimMod CreateMod(string name) {
        var mod = new SkyrimMod(ModKey.FromName(name, ModType.Plugin), SkyrimRelease.SkyrimSE);
        var npc1 = new Npc(mod) { EditorID = "NpcB" };
        mod.Npcs.Add(npc1);
        var npc2 = new Npc(mod) { EditorID = "NpcA" };
        mod.Npcs.Add(npc2);
        var armor = new Armor(mod) { EditorID = "ArmorA" };
        mod.Armors.Add(armor);
        return mod;
    }

    private static ILinkCache CreateLinkCache(params ISkyrimModGetter[] mods) => mods.ToImmutableLinkCache();

    [Fact]
    public void GetIdentifiers_ReturnsRecordsOfScopedTypes() {
        var mod = CreateMod("TestMod");
        var linkCache = CreateLinkCache(mod);

        var identifiers = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(INpcGetter)]);

        Assert.Equal(2, identifiers.Length);
        Assert.Contains(identifiers, ident => ident.EditorID == "NpcA");
        Assert.Contains(identifiers, ident => ident.EditorID == "NpcB");
        Assert.DoesNotContain(identifiers, ident => ident.EditorID == "ArmorA");
    }

    [Fact]
    public void GetIdentifiers_MultipleTypes_ReturnsAllRecords() {
        var mod = CreateMod("TestMod");
        var linkCache = CreateLinkCache(mod);

        var identifiers = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(INpcGetter), typeof(IArmorGetter)]);

        Assert.Equal(3, identifiers.Length);
    }

    [Fact]
    public void GetIdentifiers_SortedByEditorID() {
        var mod = CreateMod("TestMod");
        var linkCache = CreateLinkCache(mod);

        var identifiers = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(INpcGetter)]);

        var editorIds = identifiers.Select(x => x.EditorID).ToList();
        var sorted = editorIds.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        Assert.Equal(sorted, editorIds);
    }

    [Fact]
    public void GetIdentifiers_MultipleTypes_MergedSortedByEditorID() {
        var mod = CreateMod("TestMod");
        var linkCache = CreateLinkCache(mod);

        var identifiers = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(INpcGetter), typeof(IArmorGetter)]);

        var editorIds = identifiers.Select(x => x.EditorID).ToList();
        var sorted = editorIds.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        Assert.Equal(sorted, editorIds);
    }

    [Fact]
    public void GetIdentifiers_SameLinkCacheAndTypes_ReturnsSameInstance() {
        var mod = CreateMod("TestMod");
        var linkCache = CreateLinkCache(mod);

        var first = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(INpcGetter)]);
        var second = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(INpcGetter)]);

        Assert.Same(first, second);
    }

    [Fact]
    public void GetIdentifiers_MultipleTypes_SharesEntriesWithPerTypeIndexes() {
        var mod = CreateMod("TestMod");
        var linkCache = CreateLinkCache(mod);

        var npcs = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(INpcGetter)]);
        var armors = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(IArmorGetter)]);
        var merged = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(INpcGetter), typeof(IArmorGetter)]);

        // Merged views must reuse the entry objects of the per type indexes instead of duplicating them
        Assert.All(merged,
            entry => {
                var source = entry.EditorID!.StartsWith("Npc") ? npcs : armors;
                Assert.Contains(source, other => ReferenceEquals(other, entry));
            });
    }

    [Fact]
    public void GetIdentifiers_DifferentTypes_ReturnDifferentIndexes() {
        var mod = CreateMod("TestMod");
        var linkCache = CreateLinkCache(mod);

        var npcs = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(INpcGetter)]);
        var armors = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(IArmorGetter)]);

        Assert.NotSame(npcs, armors);
        Assert.Single(armors);
    }

    [Fact]
    public void GetIdentifiers_NewLinkCache_RebuildsIndex() {
        var mod = CreateMod("TestMod");
        var linkCache1 = CreateLinkCache(mod);
        var linkCache2 = CreateLinkCache(mod);

        var first = FormKeyLookupCache.GetIdentifiers(linkCache1, [typeof(INpcGetter)]);
        var second = FormKeyLookupCache.GetIdentifiers(linkCache2, [typeof(INpcGetter)]);

        Assert.NotSame(first, second);
        Assert.Equal(first.Length, second.Length);
    }

    [Fact]
    public void Entry_ExposesFormKeyAndEditorID() {
        var mod = CreateMod("TestMod");
        var linkCache = CreateLinkCache(mod);

        var identifiers = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(IArmorGetter)]);
        var entry = Assert.Single(identifiers);

        Assert.Equal("ArmorA", entry.EditorID);
        Assert.NotEqual(FormKey.Null, entry.FormKey);
        Assert.Equal(mod.Armors.First().FormKey, entry.FormKey);
    }

    [Fact]
    public void GetIdentifiers_EmptyTypes_ReturnsEmpty() {
        var mod = CreateMod("TestMod");
        var linkCache = CreateLinkCache(mod);

        var identifiers = FormKeyLookupCache.GetIdentifiers(linkCache, []);

        Assert.Empty(identifiers);
    }

    [Fact]
    public void Invalidate_RebuildsIndexWithNewRecords() {
        var mod = CreateMod("TestMod");
        var linkCache = mod.ToMutableLinkCache();

        var before = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(INpcGetter)]);
        Assert.Equal(2, before.Length);

        var npc3 = new Npc(mod) { EditorID = "NpcC" };
        mod.Npcs.Add(npc3);

        // Without invalidation the cached index is stale
        var stale = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(INpcGetter)]);
        Assert.Same(before, stale);

        FormKeyLookupCache.Invalidate(linkCache);
        var after = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(INpcGetter)]);
        Assert.Equal(3, after.Length);
        Assert.Contains(after, ident => ident.EditorID == "NpcC");
    }

    [Fact]
    public void Invalidate_RebuildsMergedScopes() {
        var mod = CreateMod("TestMod");
        var linkCache = mod.ToMutableLinkCache();

        var before = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(INpcGetter), typeof(IArmorGetter)]);
        Assert.Equal(3, before.Length);

        var armor2 = new Armor(mod) { EditorID = "ArmorB" };
        mod.Armors.Add(armor2);

        FormKeyLookupCache.Invalidate(linkCache);
        var after = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(INpcGetter), typeof(IArmorGetter)]);
        Assert.Equal(4, after.Length);
        Assert.Contains(after, ident => ident.EditorID == "ArmorB");
    }

    [Fact]
    public void Invalidate_UnknownLinkCache_DoesNotThrow() {
        var mod = CreateMod("TestMod");
        var linkCache = CreateLinkCache(mod);

        FormKeyLookupCache.Invalidate(linkCache);

        var identifiers = FormKeyLookupCache.GetIdentifiers(linkCache, [typeof(INpcGetter)]);
        Assert.Equal(2, identifiers.Length);
    }

    [Fact]
    public void Invalidate_NullLinkCache_DoesNotThrow() {
        FormKeyLookupCache.Invalidate(null);
    }
}
