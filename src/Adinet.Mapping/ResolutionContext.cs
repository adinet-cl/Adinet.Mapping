using System.Runtime.CompilerServices;

namespace AutoMapper;

/// <summary>Per-mapping operation options passed to a <c>Map</c> call.</summary>
public interface IMappingOperationOptions<in TSource, in TDestination>
{
    /// <summary>Arbitrary key-value items shared with contextual resolvers and actions during this call.</summary>
    Dictionary<string, object> Items { get; }
}

internal sealed class OperationOptions<TSource, TDestination> : IMappingOperationOptions<TSource, TDestination>
{
    public Dictionary<string, object> Items { get; } = new();
}

/// <summary>Contextual state passed to value resolvers and mapping actions for a single mapping call.</summary>
public sealed class ResolutionContext
{
    private readonly Dictionary<string, object>? items;
    private DepthSlot slot0, slot1, slot2, slot3;
    private Dictionary<object, int>? overflowDepths;

    internal ResolutionContext(Dictionary<string, object>? items) => this.items = items;

    internal static ResolutionContext WithoutOptions { get; } = new(null);

    internal static ResolutionContext EnsureMutable(ResolutionContext context) =>
        ReferenceEquals(context, WithoutOptions) ? new ResolutionContext(null) : context;

    /// <summary>Gets the per-call items configured via <see cref="IMappingOperationOptions{TSource, TDestination}"/>.</summary>
    public Dictionary<string, object> Items => items ?? throw new InvalidOperationException(
        "Context items require a Map overload with operation options.");

    /// <summary>Attempts to retrieve the per-call items dictionary without throwing when none was configured.</summary>
    public bool TryGetItems(out Dictionary<string, object> items)
    {
        if (this.items is not null)
        {
            items = this.items;
            return true;
        }
        items = null!;
        return false;
    }

    internal bool TryEnterDepth(object planKey, int limit, out bool atLimit)
    {
        var visits = GetDepth(planKey);
        if (visits >= limit)
        {
            atLimit = false;
            return false;
        }
        var next = visits + 1;
        SetDepth(planKey, next);
        atLimit = next == limit;
        return true;
    }

    internal void ExitDepth(object planKey)
    {
        var current = GetDepth(planKey);
        if (current > 0)
            SetDepth(planKey, current - 1);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int GetDepth(object key)
    {
        if (ReferenceEquals(slot0.Key, key)) return slot0.Count;
        if (ReferenceEquals(slot1.Key, key)) return slot1.Count;
        if (ReferenceEquals(slot2.Key, key)) return slot2.Count;
        if (ReferenceEquals(slot3.Key, key)) return slot3.Count;
        return overflowDepths is not null && overflowDepths.TryGetValue(key, out var count) ? count : 0;
    }

    private void SetDepth(object key, int count)
    {
        if (ReferenceEquals(slot0.Key, key) || slot0.Key is null) { slot0 = new(key, count); return; }
        if (ReferenceEquals(slot1.Key, key) || slot1.Key is null) { slot1 = new(key, count); return; }
        if (ReferenceEquals(slot2.Key, key) || slot2.Key is null) { slot2 = new(key, count); return; }
        if (ReferenceEquals(slot3.Key, key) || slot3.Key is null) { slot3 = new(key, count); return; }
        overflowDepths ??= new Dictionary<object, int>(ReferenceEqualityComparer.Instance);
        overflowDepths[key] = count;
    }

    private struct DepthSlot(object key, int count)
    {
        public object Key = key;
        public int Count = count;
    }
}
