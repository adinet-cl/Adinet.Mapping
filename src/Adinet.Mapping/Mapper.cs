using System.Collections;
using static AutoMapper.MapperConfiguration;

namespace AutoMapper;

// C# checks applicable members on the derived receiver first. Keeping the typed
// options overload on a base type preserves the original null-destination call.
public interface ITypedMapperOptions
{
    TDestination Map<TSource, TDestination>(TSource source, Action<IMappingOperationOptions<TSource, TDestination>> options);
}

public interface IMapper : ITypedMapperOptions
{
    TDestination ITypedMapperOptions.Map<TSource, TDestination>(TSource source, Action<IMappingOperationOptions<TSource, TDestination>> options) =>
        Map<TSource, TDestination>(source, default!, options);

    IConfigurationProvider ConfigurationProvider { get; }
    TDestination Map<TDestination>(object? source);
    TDestination Map<TDestination>(object? source, Action<IMappingOperationOptions<object, TDestination>> options) =>
        throw new NotSupportedException("This mapper does not support per-call mapping options.");
    TDestination Map<TSource, TDestination>(TSource source, TDestination destination, Action<IMappingOperationOptions<TSource, TDestination>> options) =>
        throw new NotSupportedException("This mapper does not support per-call mapping options.");
    TDestination Map<TSource, TDestination>(TSource source);
    TDestination Map<TSource, TDestination>(TSource source, TDestination destination);
}

public static class MapperOptionsExtensions
{
    // Retained for clients that explicitly called the preview.2 extension.
    public static TDestination Map<TSource, TDestination>(this IMapper mapper, TSource source,
        Action<IMappingOperationOptions<TSource, TDestination>> options) =>
        mapper is Mapper builtIn ? builtIn.MapNew(source, options) :
            mapper.Map<TSource, TDestination>(source, default!, options);
}

public abstract class TypedMapperOptions : ITypedMapperOptions
{
    public TDestination Map<TSource, TDestination>(TSource source, Action<IMappingOperationOptions<TSource, TDestination>> options) =>
        MapNew(source, options);

    internal virtual TDestination MapNew<TSource, TDestination>(TSource source, Action<IMappingOperationOptions<TSource, TDestination>> options) =>
        Map<TSource, TDestination>(source, default!, options);

    public abstract TDestination Map<TSource, TDestination>(TSource source, TDestination destination,
        Action<IMappingOperationOptions<TSource, TDestination>> options);
}

public sealed class Mapper : TypedMapperOptions, IMapper
{
    private readonly MapperConfiguration configuration;

    public Mapper(IConfigurationProvider configuration) =>
        this.configuration = configuration as MapperConfiguration ?? throw new ArgumentException("Expected a MapperConfiguration.", nameof(configuration));

    public IConfigurationProvider ConfigurationProvider => configuration;
    internal override TDestination MapNew<TSource, TDestination>(TSource source, Action<IMappingOperationOptions<TSource, TDestination>> options) =>
        (TDestination)ConvertValue(source, typeof(TSource), typeof(TDestination), null, 0, NewContext(options))!;
    public TDestination Map<TDestination>(object? source) =>
        (TDestination)ConvertValue(source, source?.GetType() ?? typeof(object), typeof(TDestination), null, 0, ResolutionContext.WithoutOptions)!;
    public TDestination Map<TSource, TDestination>(TSource source) =>
        (TDestination)ConvertValue(source, typeof(TSource), typeof(TDestination), null, 0, ResolutionContext.WithoutOptions)!;
    public TDestination Map<TSource, TDestination>(TSource source, TDestination destination) =>
        (TDestination)ConvertValue(source, typeof(TSource), typeof(TDestination), destination, 0, ResolutionContext.WithoutOptions)!;

    public TDestination Map<TDestination>(object? source, Action<IMappingOperationOptions<object, TDestination>> options) =>
        (TDestination)ConvertValue(source, source?.GetType() ?? typeof(object), typeof(TDestination), null, 0, NewContext(options))!;
    public override TDestination Map<TSource, TDestination>(TSource source, TDestination destination, Action<IMappingOperationOptions<TSource, TDestination>> options) =>
        (TDestination)ConvertValue(source, typeof(TSource), typeof(TDestination), destination, 0, NewContext(options))!;

    private static ResolutionContext NewContext<TSource, TDestination>(Action<IMappingOperationOptions<TSource, TDestination>> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var options = new OperationOptions<TSource, TDestination>();
        configure(options);
        return new ResolutionContext(options.Items);
    }

    internal static Type? EnumerableElement(Type type) =>
        type == typeof(string) ? null : type.GetInterfaces().Prepend(type)
            .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>))?.GetGenericArguments()[0];

    internal static Type? CollectionElement(Type type)
    {
        if (type.IsArray && type.GetArrayRank() == 1) return type.GetElementType();
        if (!type.IsGenericType || type.GetGenericArguments().Length != 1) return null;
        var item = type.GetGenericArguments()[0];
        return type.IsAssignableFrom(typeof(List<>).MakeGenericType(item)) ? item : null;
    }

    private sealed record DepthFrame(MappingPlan Plan, int Visits, DepthFrame? Parent)
    {
        public static int Count(DepthFrame? frame, MappingPlan plan)
        {
            for (; frame is not null; frame = frame.Parent)
                if (ReferenceEquals(frame.Plan, plan)) return frame.Visits;
            return 0;
        }
    }

    private object? ConvertValue(object? source, Type declared, Type destination, object? existing,
        int depth, ResolutionContext context) =>
        ConvertValue(source, declared, destination, existing, depth, context, CollectionElement(destination), null);

    private object? ConvertValue(object? source, Type declared, Type destination, object? existing,
        int depth, ResolutionContext context, Type? element, DepthFrame? frame,
        bool skipListItems = false, bool mayUsePlan = true)
    {
        if (depth > 64) throw new AutoMapperMappingException("Mapping exceeded the supported depth; check for a circular reference.");
        if (source is null)
        {
            if (element is not null) return MapCollection(null, element, destination, declared, depth, context, frame);
            return existing ?? (destination.IsValueType ? Activator.CreateInstance(destination) : null);
        }

        var runtime = source.GetType();
        var pair = new Pair(runtime, destination);
        if (mayUsePlan && (configuration.TryPlan(pair, out var plan) ||
            (runtime != declared && configuration.TryPlan(new(declared, destination), out plan))))
        {
            var atDepthLimit = false;
            if (plan.DepthLimit > 0)
            {
                var visits = DepthFrame.Count(frame, plan);
                if (visits >= plan.DepthLimit)
                    return destination.IsValueType ? Activator.CreateInstance(destination) : null;

                frame = new(plan, visits + 1, frame);
                atDepthLimit = frame.Visits == plan.DepthLimit;
                // The fallback guard covers consecutive unbounded steps, not a configured pair's visits.
                depth = 0;
            }
            var target = existing ?? CreateDestination(destination);
            if (depth < 64 && plan.CompiledAssignments is { } compiled)
                compiled.Value(source, target, pair);
            else foreach (var binding in plan.Bindings)
            {
                var (property, rule, mayUseMemberPlan) = binding;
                if (rule?.Read is null) continue;
                try
                {
                    var value = ConvertValue(rule.Read(source, target, property, context), rule.SourceType,
                        property.PropertyType, null, depth + 1, context, binding.CollectionElement, frame,
                        skipListItems: atDepthLimit, mayUsePlan: mayUseMemberPlan);
                    property.SetValue(target, value);
                }
                catch (Exception ex)
                {
                    throw new AutoMapperMappingException($"Cannot map {pair}.{property.Name}: {ex.Message}", ex);
                }
            }
            foreach (var action in plan.AfterMapActions) action(source, target, context);
            return target;
        }

        if (element is not null && source is IEnumerable collection && source is not string)
            return MapCollection(skipListItems && !destination.IsArray ? null : collection,
                element, destination, declared, depth, context, frame);
        if (destination.IsInstanceOfType(source)) return source;
        throw new AutoMapperMappingException($"No map for {pair}. Use CreateMap to register it.");
    }

    private static object CreateDestination(Type destination)
    {
        try { return Activator.CreateInstance(destination)!; }
        catch (Exception ex) { throw new AutoMapperMappingException($"Cannot construct {destination.Name}; provide a public parameterless constructor.", ex); }
    }

    private object MapCollection(IEnumerable? source, Type element, Type destination, Type declared,
        int depth, ResolutionContext context, DepthFrame? frame)
    {
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(element))!;
        var sourceElement = EnumerableElement(declared) ?? typeof(object);
        if (source is not null)
        {
            var nestedElement = CollectionElement(element);
            foreach (var value in source)
                list.Add(ConvertValue(value, sourceElement, element, null, depth + 1, context, nestedElement, frame));
        }
        if (!destination.IsArray) return list;
        var array = Array.CreateInstance(element, list.Count);
        list.CopyTo(array, 0);
        return array;
    }
}
