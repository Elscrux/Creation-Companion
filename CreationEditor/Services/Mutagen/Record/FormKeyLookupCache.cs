using System.Runtime.CompilerServices;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
namespace CreationEditor.Services.Mutagen.Record;

/// <summary>
/// Shared static cache of record identifiers per link cache and record type.
/// Only one form key picker can be focused at a time, so all picker instances can share a single
/// enumeration of the link cache instead of enumerating it per instance.
/// Entries are keyed on the link cache instance, so replacing the link cache invalidates automatically.
/// Identifier indexes are built per record type and combined views for multi type scopes are merged from
/// the per type indexes, so every record is only stored once regardless of how many scopes request it.
/// <see cref="Invalidate"/> drops all indexes of a link cache, e.g. when records were changed through the
/// record controller. Indexes are rebuilt lazily on the next <see cref="GetIdentifiers"/> call.
/// </summary>
public static class FormKeyLookupCache {
    /// <summary>Lightweight identifier entry stored in the cache.</summary>
    public sealed record Entry(FormKey FormKey, string? EditorID) : IMajorRecordIdentifierGetter;

    private sealed class LinkCacheEntry {
        public readonly object Lock = new();
        public int Generation;
        public readonly Dictionary<System.Type, Entry[]> PerTypeIndexes = new();
        public readonly Dictionary<string, Entry[]> ScopeIndexes = new();
    }

    private static readonly ConditionalWeakTable<ILinkCache, LinkCacheEntry> Cache = new();

    /// <summary>
    /// Returns all record identifiers of the given types in the link cache, sorted by EditorID.
    /// The result is cached and shared between all callers using the same link cache and type scope.
    /// </summary>
    public static Entry[] GetIdentifiers(ILinkCache linkCache, IReadOnlyCollection<System.Type> types) {
        if (types.Count == 0) return [];

        var linkCacheEntry = Cache.GetValue(linkCache, static _ => new LinkCacheEntry());

        // Single type scopes are the common case and can be served from the per type index directly
        if (types.Count == 1) return GetPerTypeIndex(linkCache, linkCacheEntry, types.First());

        var scopeKey = ToScopeKey(types);
        while (true) {
            int generation;
            lock (linkCacheEntry.Lock) {
                generation = linkCacheEntry.Generation;
                if (linkCacheEntry.ScopeIndexes.TryGetValue(scopeKey, out var cached)) return cached;
            }

            var perTypeIndexes = new Entry[types.Count][];
            var i = 0;
            foreach (var type in types) {
                perTypeIndexes[i++] = GetPerTypeIndex(linkCache, linkCacheEntry, type);
            }

            var merged = Merge(perTypeIndexes);
            lock (linkCacheEntry.Lock) {
                // The cache was invalidated while building, discard and retry with the fresh state
                if (linkCacheEntry.Generation != generation) continue;

                linkCacheEntry.ScopeIndexes[scopeKey] = merged;
                return merged;
            }
        }
    }

    /// <summary>
    /// Drops all cached indexes of the given link cache, e.g. after records were created, deleted or renamed.
    /// Indexes are rebuilt lazily on the next <see cref="GetIdentifiers"/> call.
    /// </summary>
    public static void Invalidate(ILinkCache? linkCache) {
        if (linkCache is null) return;
        if (!Cache.TryGetValue(linkCache, out var linkCacheEntry)) return;

        lock (linkCacheEntry.Lock) {
            linkCacheEntry.Generation++;
            linkCacheEntry.PerTypeIndexes.Clear();
            linkCacheEntry.ScopeIndexes.Clear();
        }
    }

    private static Entry[] GetPerTypeIndex(ILinkCache linkCache, LinkCacheEntry linkCacheEntry, System.Type type) {
        while (true) {
            int generation;
            lock (linkCacheEntry.Lock) {
                generation = linkCacheEntry.Generation;
                if (linkCacheEntry.PerTypeIndexes.TryGetValue(type, out var cached)) return cached;
            }

            var built = BuildPerTypeIndex(linkCache, type);
            lock (linkCacheEntry.Lock) {
                if (linkCacheEntry.Generation != generation) continue;

                return linkCacheEntry.PerTypeIndexes[type] = built;
            }
        }
    }

    private static Entry[] BuildPerTypeIndex(ILinkCache linkCache, System.Type type) {
        return linkCache.AllIdentifiers(type)
            .Select(ident => new Entry(ident.FormKey, ident.EditorID))
            .OrderBy(x => x.EditorID, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string ToScopeKey(IReadOnlyCollection<System.Type> types) {
        return string.Join("|", types.Select(t => t.FullName).Distinct().OrderBy(x => x, StringComparer.Ordinal));
    }

    private static Entry[] Merge(Entry[][] indexes) {
        var nonEmpty = Array.FindAll(indexes, static x => x.Length > 0);
        if (nonEmpty.Length == 0) return [];

        var merged = nonEmpty[0];
        for (var i = 1; i < nonEmpty.Length; i++) {
            merged = MergeTwo(merged, nonEmpty[i]);
        }
        return merged;
    }

    private static Entry[] MergeTwo(Entry[] first, Entry[] second) {
        var result = new Entry[first.Length + second.Length];
        var i = 0;
        var j = 0;
        var k = 0;
        while (i < first.Length && j < second.Length) {
            result[k++] = StringComparer.OrdinalIgnoreCase.Compare(first[i].EditorID, second[j].EditorID) <= 0
                ? first[i++]
                : second[j++];
        }
        while (i < first.Length) {
            result[k++] = first[i++];
        }
        while (j < second.Length) {
            result[k++] = second[j++];
        }
        return result;
    }
}
