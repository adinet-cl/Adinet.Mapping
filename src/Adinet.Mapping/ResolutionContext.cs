using System.Runtime.CompilerServices;

namespace AutoMapper;

/// <summary>Per-mapping operation options passed to a <c>Map</c> call.</summary>
public interface IMappingOperationOptions<TSource, TDestination>
{
    /// <summary>Arbitrary key-value items shared with contextual resolvers and actions during this call.</summary>
    Dictionary<string, object> Items { get; }

    /// <summary>Registers an action executed before member mapping for this call.</summary>
    void BeforeMap(Action<TSource, TDestination> beforeFunction) =>
        throw new NotSupportedException("This mapping operation options instance does not support BeforeMap.");

    /// <summary>Registers an action executed after member mapping for this call.</summary>
    void AfterMap(Action<TSource, TDestination> afterFunction) =>
        throw new NotSupportedException("This mapping operation options instance does not support AfterMap.");
}

internal sealed class OperationOptions<TSource, TDestination> : IMappingOperationOptions<TSource, TDestination>
{
    public Dictionary<string, object> Items { get; } = new();
    public Action<object?, object?>? BeforeMapAction { get; private set; }
    public Action<object?, object?>? AfterMapAction { get; private set; }

    public void BeforeMap(Action<TSource, TDestination> beforeFunction)
    {
        ArgumentNullException.ThrowIfNull(beforeFunction);
        BeforeMapAction += (s, d) => beforeFunction((TSource)s!, (TDestination)d!);
    }

    public void AfterMap(Action<TSource, TDestination> afterFunction)
    {
        ArgumentNullException.ThrowIfNull(afterFunction);
        AfterMapAction += (s, d) => afterFunction((TSource)s!, (TDestination)d!);
    }
}

/// <summary>Contextual state passed to value resolvers and mapping actions for a single mapping call.</summary>
public sealed class ResolutionContext
{
    private readonly Dictionary<string, object>? items;
    private readonly Action<object?, object?>? perCallBeforeMap;
    private readonly Action<object?, object?>? perCallAfterMap;
    private DepthSlot slot0, slot1, slot2, slot3;
    private Dictionary<object, int>? overflowDepths;

    internal ResolutionContext(
        Dictionary<string, object>? items,
        Func<Type, object>? serviceCtor = null,
        Action<object?, object?>? perCallBeforeMap = null,
        Action<object?, object?>? perCallAfterMap = null)
    {
        this.items = items;
        ServiceCtor = serviceCtor ?? DefaultServiceCtor;
        this.perCallBeforeMap = perCallBeforeMap;
        this.perCallAfterMap = perCallAfterMap;
    }

    internal static Func<Type, object> DefaultServiceCtor { get; } =
        static type => Activator.CreateInstance(type)
            ?? throw new AutoMapperMappingException($"Cannot instantiate {type.Name}.");

    internal static ResolutionContext WithoutOptions { get; } = new(null);

    internal Func<Type, object> ServiceCtor { get; }

    internal bool HasPerCallBeforeMap => perCallBeforeMap is not null;
    internal bool HasPerCallAfterMap => perCallAfterMap is not null;

    internal void InvokePerCallBeforeMap(object? source, object? destination) =>
        perCallBeforeMap?.Invoke(source, destination);

    internal void InvokePerCallAfterMap(object? source, object? destination) =>
        perCallAfterMap?.Invoke(source, destination);

    internal TService CreateService<TService>() => (TService)ServiceCtor(typeof(TService));
    internal object CreateService(Type type) => ServiceCtor(type);

    internal static ResolutionContext EnsureMutable(ResolutionContext context) =>
        ReferenceEquals(context, WithoutOptions) ? new ResolutionContext(null, context.ServiceCtor) : context;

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
