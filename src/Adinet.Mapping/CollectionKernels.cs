using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace AutoMapper;

internal static class CollectionKernels
{
    public static TDst[]? MapToArray<TSrc, TDst>(
        IEnumerable<TSrc>? source,
        Func<TSrc, TDst, bool, int, ResolutionContext, TDst> mapElement,
        int depth,
        ResolutionContext context,
        bool allowNull)
    {
        if (source is null)
            return allowNull ? null : [];

        if (source is TSrc[] srcArray)
        {
            if (srcArray.Length == 0) return [];
            var result = new TDst[srcArray.Length];
            for (var i = 0; i < srcArray.Length; i++)
                result[i] = mapElement(srcArray[i], default!, false, depth, context);
            return result;
        }

        if (source is List<TSrc> srcList)
        {
            var count = srcList.Count;
            if (count == 0) return [];
            var result = new TDst[count];
            var span = CollectionsMarshal.AsSpan(srcList);
            for (var i = 0; i < span.Length; i++)
                result[i] = mapElement(span[i], default!, false, depth, context);
            return result;
        }

        if (source is ICollection<TSrc> collection)
        {
            var count = collection.Count;
            if (count == 0) return [];
            var result = new TDst[count];
            var i = 0;
            foreach (var item in collection)
                result[i++] = mapElement(item, default!, false, depth, context);
            return result;
        }

        var list = new List<TDst>();
        foreach (var item in source)
            list.Add(mapElement(item, default!, false, depth, context));
        return list.ToArray();
    }

    public static List<TDst>? MapToList<TSrc, TDst>(
        IEnumerable<TSrc>? source,
        Func<TSrc, TDst, bool, int, ResolutionContext, TDst> mapElement,
        int depth,
        ResolutionContext context,
        bool allowNull)
    {
        if (source is null)
            return allowNull ? null : [];

        if (source is List<TSrc> srcList)
        {
            var count = srcList.Count;
            var result = new List<TDst>(count);
            if (count == 0) return result;
            CollectionsMarshal.SetCount(result, count);
            var srcSpan = CollectionsMarshal.AsSpan(srcList);
            var dstSpan = CollectionsMarshal.AsSpan(result);
            for (var i = 0; i < srcSpan.Length; i++)
                dstSpan[i] = mapElement(srcSpan[i], default!, false, depth, context);
            return result;
        }

        if (source is TSrc[] srcArray)
        {
            var count = srcArray.Length;
            var result = new List<TDst>(count);
            if (count == 0) return result;
            CollectionsMarshal.SetCount(result, count);
            var dstSpan = CollectionsMarshal.AsSpan(result);
            for (var i = 0; i < srcArray.Length; i++)
                dstSpan[i] = mapElement(srcArray[i], default!, false, depth, context);
            return result;
        }

        if (source is ICollection<TSrc> collection)
        {
            var count = collection.Count;
            var result = new List<TDst>(count);
            foreach (var item in collection)
                result.Add(mapElement(item, default!, false, depth, context));
            return result;
        }

        var list = new List<TDst>();
        foreach (var item in source)
            list.Add(mapElement(item, default!, false, depth, context));
        return list;
    }

    public static HashSet<TDst>? MapToHashSet<TSrc, TDst>(
        IEnumerable<TSrc>? source,
        Func<TSrc, TDst, bool, int, ResolutionContext, TDst> mapElement,
        int depth,
        ResolutionContext context,
        bool allowNull)
    {
        if (source is null)
            return allowNull ? null : [];

        var capacity = source is ICollection<TSrc> col ? col.Count : 0;
        var set = capacity > 0 ? new HashSet<TDst>(capacity) : new HashSet<TDst>();
        foreach (var item in source)
            set.Add(mapElement(item, default!, false, depth, context));
        return set;
    }

    public static Dictionary<TDstK, TDstV>? MapToDictionary<TSrcK, TSrcV, TDstK, TDstV>(
        IEnumerable<KeyValuePair<TSrcK, TSrcV>>? source,
        Func<TSrcK, TDstK, bool, int, ResolutionContext, TDstK> mapKey,
        Func<TSrcV, TDstV, bool, int, ResolutionContext, TDstV> mapValue,
        int depth,
        ResolutionContext context,
        bool allowNull)
        where TDstK : notnull
    {
        if (source is null)
            return allowNull ? null : [];

        var capacity = source is ICollection<KeyValuePair<TSrcK, TSrcV>> col ? col.Count : 0;
        var dict = capacity > 0 ? new Dictionary<TDstK, TDstV>(capacity) : new Dictionary<TDstK, TDstV>();
        foreach (var kv in source)
            dict[mapKey(kv.Key, default!, false, depth, context)] = mapValue(kv.Value, default!, false, depth, context);
        return dict;
    }

    public static TCollection? MapToCustomCollection<TCollection, TSrc, TDst>(
        IEnumerable<TSrc>? source,
        Func<TSrc, TDst, bool, int, ResolutionContext, TDst> mapElement,
        int depth,
        ResolutionContext context,
        bool allowNull)
        where TCollection : class, ICollection<TDst>, new()
    {
        if (source is null)
            return allowNull ? null : new TCollection();

        var result = new TCollection();
        foreach (var item in source)
            result.Add(mapElement(item, default!, false, depth, context));
        return result;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T[]? CopyArray<T>(IEnumerable<T>? source, bool allowNull)
    {
        if (source is null)
            return allowNull ? null : [];
        if (source is T[] arr)
            return arr.Length == 0 ? [] : (T[])arr.Clone();
        if (source is List<T> list)
            return list.Count == 0 ? [] : [.. list];
        return Enumerable.ToArray(source);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static List<T>? CopyList<T>(IEnumerable<T>? source, bool allowNull)
    {
        if (source is null)
            return allowNull ? null : [];
        return [.. source];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static HashSet<T>? CopyHashSet<T>(IEnumerable<T>? source, bool allowNull) =>
        source is null ? (allowNull ? null : []) : [.. source];

    public static TDst[]? MapToArrayWithPlan<TSrc, TDst>(
        IEnumerable<TSrc>? source,
        MapperConfiguration.MappingPlan elemPlan,
        int depth,
        ResolutionContext context,
        bool allowNull)
    {
        if (source is null)
            return allowNull ? null : [];

        if (depth > 64) CompiledPlanBuilder.ThrowDepthExceeded();
        var fn = elemPlan.GetOrCompileTyped<TSrc, TDst>();

        if (source is TSrc[] srcArray)
        {
            if (srcArray.Length == 0) return [];
            var result = new TDst[srcArray.Length];
            for (var i = 0; i < srcArray.Length; i++)
            {
                var item = srcArray[i];
                result[i] = item is null ? default! : fn(item, default!, false, depth, context);
            }
            return result;
        }

        if (source is List<TSrc> srcList)
        {
            var count = srcList.Count;
            if (count == 0) return [];
            var result = new TDst[count];
            var span = CollectionsMarshal.AsSpan(srcList);
            for (var i = 0; i < span.Length; i++)
            {
                var item = span[i];
                result[i] = item is null ? default! : fn(item, default!, false, depth, context);
            }
            return result;
        }

        if (source is ICollection<TSrc> collection)
        {
            var count = collection.Count;
            if (count == 0) return [];
            var result = new TDst[count];
            var i = 0;
            foreach (var item in collection)
                result[i++] = item is null ? default! : fn(item, default!, false, depth, context);
            return result;
        }

        var list = new List<TDst>();
        foreach (var item in source)
            list.Add(item is null ? default! : fn(item, default!, false, depth, context));
        return list.ToArray();
    }

    public static List<TDst>? MapToListWithPlan<TSrc, TDst>(
        IEnumerable<TSrc>? source,
        MapperConfiguration.MappingPlan elemPlan,
        int depth,
        ResolutionContext context,
        bool allowNull)
    {
        if (source is null)
            return allowNull ? null : [];

        if (depth > 64) CompiledPlanBuilder.ThrowDepthExceeded();
        var fn = elemPlan.GetOrCompileTyped<TSrc, TDst>();

        if (source is List<TSrc> srcList)
        {
            var count = srcList.Count;
            var result = new List<TDst>(count);
            if (count == 0) return result;
            CollectionsMarshal.SetCount(result, count);
            var srcSpan = CollectionsMarshal.AsSpan(srcList);
            var dstSpan = CollectionsMarshal.AsSpan(result);
            for (var i = 0; i < srcSpan.Length; i++)
            {
                var item = srcSpan[i];
                dstSpan[i] = item is null ? default! : fn(item, default!, false, depth, context);
            }
            return result;
        }

        if (source is TSrc[] srcArray)
        {
            var count = srcArray.Length;
            var result = new List<TDst>(count);
            if (count == 0) return result;
            CollectionsMarshal.SetCount(result, count);
            var dstSpan = CollectionsMarshal.AsSpan(result);
            for (var i = 0; i < srcArray.Length; i++)
            {
                var item = srcArray[i];
                dstSpan[i] = item is null ? default! : fn(item, default!, false, depth, context);
            }
            return result;
        }

        if (source is ICollection<TSrc> collection)
        {
            var result = new List<TDst>(collection.Count);
            foreach (var item in collection)
                result.Add(item is null ? default! : fn(item, default!, false, depth, context));
            return result;
        }

        var list = new List<TDst>();
        foreach (var item in source)
            list.Add(item is null ? default! : fn(item, default!, false, depth, context));
        return list;
    }

    public static HashSet<TDst>? MapToHashSetWithPlan<TSrc, TDst>(
        IEnumerable<TSrc>? source,
        MapperConfiguration.MappingPlan elemPlan,
        int depth,
        ResolutionContext context,
        bool allowNull)
    {
        if (source is null)
            return allowNull ? null : [];

        if (depth > 64) CompiledPlanBuilder.ThrowDepthExceeded();
        var fn = elemPlan.GetOrCompileTyped<TSrc, TDst>();
        var capacity = source is ICollection<TSrc> col ? col.Count : 0;
        var set = capacity > 0 ? new HashSet<TDst>(capacity) : new HashSet<TDst>();
        foreach (var item in source)
            set.Add(item is null ? default! : fn(item, default!, false, depth, context));
        return set;
    }
}
