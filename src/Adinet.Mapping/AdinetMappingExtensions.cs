using System.Runtime.CompilerServices;

namespace AutoMapper;

/// <summary>Modern .NET extension helpers on <see cref="IMapper"/> for zero-allocation spans, async streams, and exception-free batch mapping.</summary>
public static class AdinetMappingExtensions
{
    /// <summary>Maps all elements of <paramref name="source"/> directly into <paramref name="destination"/> without intermediate collection allocations.</summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDestination">The destination element type.</typeparam>
    /// <param name="mapper">The mapper instance.</param>
    /// <param name="source">The mutable source span of elements to map.</param>
    /// <param name="destination">The pre-allocated destination span receiving mapped elements.</param>
    /// <returns>The number of mapped elements written to <paramref name="destination"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="mapper"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="destination"/> is shorter than <paramref name="source"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int MapSpan<TSource, TDestination>(
        this IMapper mapper,
        Span<TSource> source,
        Span<TDestination> destination) =>
        MapSpan(mapper, (ReadOnlySpan<TSource>)source, destination);

    /// <summary>Maps all elements of <paramref name="source"/> directly into <paramref name="destination"/> without intermediate collection allocations.</summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDestination">The destination element type.</typeparam>
    /// <param name="mapper">The mapper instance.</param>
    /// <param name="source">The source span of elements to map.</param>
    /// <param name="destination">The pre-allocated destination span receiving mapped elements.</param>
    /// <returns>The number of mapped elements written to <paramref name="destination"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="mapper"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="destination"/> is shorter than <paramref name="source"/>.</exception>
    public static int MapSpan<TSource, TDestination>(
        this IMapper mapper,
        ReadOnlySpan<TSource> source,
        Span<TDestination> destination)
    {
        ArgumentNullException.ThrowIfNull(mapper);

        if (source.IsEmpty)
            return 0;

        if (destination.Length < source.Length)
            throw new ArgumentException("Destination span length must be at least equal to source span length.", nameof(destination));

        if (mapper is Mapper builtIn)
            return builtIn.MapSpanCore(source, destination);

        for (var i = 0; i < source.Length; i++)
            destination[i] = mapper.Map<TSource, TDestination>(source[i]);

        return source.Length;
    }

    /// <summary>Lazily maps an <see cref="IAsyncEnumerable{T}"/> stream element by element without buffering the entire sequence in memory.</summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDestination">The destination element type.</typeparam>
    /// <param name="mapper">The mapper instance.</param>
    /// <param name="source">The asynchronous sequence of source items.</param>
    /// <param name="cancellationToken">A cancellation token observed while iterating <paramref name="source"/>.</param>
    /// <returns>An asynchronous stream yielding mapped <typeparamref name="TDestination"/> elements.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="mapper"/> or <paramref name="source"/> is <see langword="null"/>.</exception>
    public static IAsyncEnumerable<TDestination> MapStream<TSource, TDestination>(
        this IMapper mapper,
        IAsyncEnumerable<TSource> source,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mapper);
        ArgumentNullException.ThrowIfNull(source);

        return MapStreamIterator<TSource, TDestination>(mapper, source, cancellationToken);
    }

    private static async IAsyncEnumerable<TDestination> MapStreamIterator<TSource, TDestination>(
        IMapper mapper,
        IAsyncEnumerable<TSource> source,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (mapper is Mapper builtIn &&
            builtIn.TryGetFastNewDelegate<TSource, TDestination>(out var fastNew, out var sharedContext))
        {
            await foreach (var item in source.WithCancellation(cancellationToken).ConfigureAwait(false))
                yield return fastNew(item, sharedContext);
            yield break;
        }

        await foreach (var item in source.WithCancellation(cancellationToken).ConfigureAwait(false))
            yield return mapper.Map<TSource, TDestination>(item);
    }

    /// <summary>Attempts to map <paramref name="source"/> to <typeparamref name="TDestination"/> without throwing on mapping failures.</summary>
    /// <typeparam name="TSource">The declared source type.</typeparam>
    /// <typeparam name="TDestination">The destination type.</typeparam>
    /// <param name="mapper">The mapper instance.</param>
    /// <param name="source">The source value to map.</param>
    /// <param name="result">When this method returns <see langword="true"/>, the mapped destination instance; otherwise <see langword="default"/>.</param>
    /// <param name="error">When this method returns <see langword="false"/>, the exception thrown during mapping; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if mapping succeeded; otherwise <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="mapper"/> is <see langword="null"/>.</exception>
    public static bool TryMap<TSource, TDestination>(
        this IMapper mapper,
        TSource source,
        out TDestination result,
        out Exception? error)
    {
        ArgumentNullException.ThrowIfNull(mapper);

        try
        {
            result = mapper.Map<TSource, TDestination>(source);
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            result = default!;
            error = ex;
            return false;
        }
    }

    /// <summary>Attempts to map an untyped <paramref name="source"/> to <typeparamref name="TDestination"/> without throwing on mapping failures.</summary>
    /// <typeparam name="TDestination">The destination type.</typeparam>
    /// <param name="mapper">The mapper instance.</param>
    /// <param name="source">The source object to map.</param>
    /// <param name="result">When this method returns <see langword="true"/>, the mapped destination instance; otherwise <see langword="default"/>.</param>
    /// <param name="error">When this method returns <see langword="false"/>, the exception thrown during mapping; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if mapping succeeded; otherwise <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="mapper"/> is <see langword="null"/>.</exception>
    public static bool TryMap<TDestination>(
        this IMapper mapper,
        object? source,
        out TDestination result,
        out Exception? error)
    {
        ArgumentNullException.ThrowIfNull(mapper);

        try
        {
            result = mapper.Map<TDestination>(source);
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not StackOverflowException)
        {
            result = default!;
            error = ex;
            return false;
        }
    }
}
