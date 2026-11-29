namespace AutoMapper;

public interface IMappingOperationOptions<in TSource, in TDestination>
{
    Dictionary<string, object> Items { get; }
}

internal sealed class OperationOptions<TSource, TDestination> : IMappingOperationOptions<TSource, TDestination>
{
    public Dictionary<string, object> Items { get; } = new();
}

public sealed class ResolutionContext
{
    private readonly Dictionary<string, object>? items;
    internal ResolutionContext(Dictionary<string, object>? items) => this.items = items;
    internal static ResolutionContext WithoutOptions { get; } = new(null);

    public Dictionary<string, object> Items => items ?? throw new InvalidOperationException(
        "Context items require a Map overload with operation options.");
}
