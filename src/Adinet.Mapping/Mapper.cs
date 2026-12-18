using System.Collections;
using System.Runtime.CompilerServices;
using static AutoMapper.MapperConfiguration;

namespace AutoMapper;

// C# checks applicable members on the derived receiver first. Keeping the typed
// options overload on a base type preserves the original null-destination call.
/// <summary>Base interface providing typed per-call options overloads.</summary>
public interface ITypedMapperOptions
{
    /// <summary>Maps <paramref name="source"/> to a new <typeparamref name="TDestination"/> with per-call options.</summary>
    TDestination Map<TSource, TDestination>(TSource source, Action<IMappingOperationOptions<TSource, TDestination>> options);
}

/// <summary>Runtime object mapper interface.</summary>
public interface IMapper : ITypedMapperOptions
{
    TDestination ITypedMapperOptions.Map<TSource, TDestination>(TSource source, Action<IMappingOperationOptions<TSource, TDestination>> options) =>
        Map<TSource, TDestination>(source, default!, options);

    /// <summary>The configuration provider backing this mapper.</summary>
    IConfigurationProvider ConfigurationProvider { get; }

    /// <summary>Maps <paramref name="source"/> to a new <typeparamref name="TDestination"/>.</summary>
    TDestination Map<TDestination>(object? source);

    /// <summary>Maps <paramref name="source"/> to a new <typeparamref name="TDestination"/> with per-call options.</summary>
    TDestination Map<TDestination>(object? source, Action<IMappingOperationOptions<object, TDestination>> options) =>
        throw new NotSupportedException("This mapper does not support per-call mapping options.");

    /// <summary>Maps <paramref name="source"/> onto <paramref name="destination"/> with per-call options.</summary>
    TDestination Map<TSource, TDestination>(TSource source, TDestination destination, Action<IMappingOperationOptions<TSource, TDestination>> options) =>
        throw new NotSupportedException("This mapper does not support per-call mapping options.");

    /// <summary>Maps <paramref name="source"/> to a new <typeparamref name="TDestination"/>.</summary>
    TDestination Map<TSource, TDestination>(TSource source);

    /// <summary>Maps <paramref name="source"/> onto <paramref name="destination"/>.</summary>
    TDestination Map<TSource, TDestination>(TSource source, TDestination destination);

    /// <summary>Maps <paramref name="source"/> from <paramref name="sourceType"/> to <paramref name="destinationType"/>.</summary>
    object Map(object? source, Type sourceType, Type destinationType) =>
        throw new NotSupportedException("This mapper does not support non-generic Map overloads.");

    /// <summary>Maps <paramref name="source"/> onto <paramref name="destination"/> using runtime types.</summary>
    object Map(object? source, object? destination, Type sourceType, Type destinationType) =>
        throw new NotSupportedException("This mapper does not support non-generic Map overloads.");

    /// <summary>Maps <paramref name="source"/> using runtime types and per-call options.</summary>
    object Map(object? source, Type sourceType, Type destinationType, Action<IMappingOperationOptions<object, object>> opts) =>
        throw new NotSupportedException("This mapper does not support non-generic Map overloads.");

    /// <summary>Maps <paramref name="source"/> onto <paramref name="destination"/> using runtime types and per-call options.</summary>
    object Map(object? source, object? destination, Type sourceType, Type destinationType, Action<IMappingOperationOptions<object, object>> opts) =>
        throw new NotSupportedException("This mapper does not support non-generic Map overloads.");
}

/// <summary>Extension methods for <see cref="IMapper"/>.</summary>
public static class MapperOptionsExtensions
{
    // Retained for clients that explicitly called the preview.2 extension.
    /// <summary>Maps <paramref name="source"/> to a new <typeparamref name="TDestination"/> with per-call options.</summary>
    public static TDestination Map<TSource, TDestination>(this IMapper mapper, TSource source,
        Action<IMappingOperationOptions<TSource, TDestination>> options) =>
        mapper is Mapper builtIn ? builtIn.MapNew(source, options) :
            mapper.Map<TSource, TDestination>(source, default!, options);
}

/// <summary>Base class preserving C# overload resolution for typed <c>Map</c> calls with options.</summary>
public abstract class TypedMapperOptions : ITypedMapperOptions
{
    /// <summary>Maps <paramref name="source"/> to a new <typeparamref name="TDestination"/> with per-call options.</summary>
    public TDestination Map<TSource, TDestination>(TSource source, Action<IMappingOperationOptions<TSource, TDestination>> options) =>
        MapNew(source, options);

    internal virtual TDestination MapNew<TSource, TDestination>(TSource source, Action<IMappingOperationOptions<TSource, TDestination>> options) =>
        Map<TSource, TDestination>(source, default!, options);

    /// <summary>Maps <paramref name="source"/> onto <paramref name="destination"/> with per-call options.</summary>
    public abstract TDestination Map<TSource, TDestination>(TSource source, TDestination destination,
        Action<IMappingOperationOptions<TSource, TDestination>> options);
}

/// <summary>Default <see cref="IMapper"/> implementation backed by <see cref="MapperConfiguration"/>.</summary>
public sealed class Mapper : TypedMapperOptions, IMapper
{
    private readonly MapperConfiguration configuration;
    private readonly Func<Type, object>? serviceCtor;
    private readonly ResolutionContext defaultContext;

    /// <summary>Initializes a new <see cref="Mapper"/> for the given configuration.</summary>
    public Mapper(IConfigurationProvider configuration)
        : this(configuration, (configuration as MapperConfiguration)?.DefaultServiceCtor)
    {
    }

    /// <summary>Initializes a new <see cref="Mapper"/> with an explicit service factory for resolvers and converters.</summary>
    public Mapper(IConfigurationProvider configuration, Func<Type, object>? serviceCtor)
    {
        this.configuration = configuration as MapperConfiguration
            ?? throw new ArgumentException("Expected a MapperConfiguration.", nameof(configuration));
        this.serviceCtor = serviceCtor ?? this.configuration.DefaultServiceCtor;
        defaultContext = new ResolutionContext(null, this.serviceCtor, mapper: this, isImmutableDefault: true);
    }

    /// <inheritdoc />
    public IConfigurationProvider ConfigurationProvider => configuration;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ResolutionContext InitialContext() =>
        configuration.RequiresCallContext
            ? new ResolutionContext(null, serviceCtor, mapper: this)
            : defaultContext;

    internal bool TryGetFastNewDelegate<TSource, TDestination>(
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Func<TSource, ResolutionContext, TDestination>? fastNew,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out ResolutionContext? reusableContext)
    {
        if (!configuration.RequiresCallContext &&
            configuration.TryPlan(new Pair(typeof(TSource), typeof(TDestination)), out var plan) &&
            plan.SupportsCompiledExecution &&
            !plan.PreserveReferences &&
            plan.DepthLimit <= 0 &&
            !configuration.HasPolymorphicSourcePlans(typeof(TSource), typeof(TDestination)))
        {
            fastNew = plan.GetOrCompileFastNew<TSource, TDestination>();
            reusableContext = defaultContext;
            return true;
        }

        fastNew = null;
        reusableContext = null;
        return false;
    }

    internal int MapSpanCore<TSource, TDestination>(ReadOnlySpan<TSource> source, Span<TDestination> destination)
    {
        if (TryGetFastNewDelegate<TSource, TDestination>(out var fastNew, out var sharedContext))
        {
            for (var i = 0; i < source.Length; i++)
                destination[i] = fastNew(source[i], sharedContext);
            return source.Length;
        }

        for (var i = 0; i < source.Length; i++)
            destination[i] = MapTypedCore<TSource, TDestination>(source[i], default!, hasExisting: false, InitialContext());

        return source.Length;
    }

    internal override TDestination MapNew<TSource, TDestination>(TSource source, Action<IMappingOperationOptions<TSource, TDestination>> options) =>
        MapTypedCore<TSource, TDestination>(source, default!, hasExisting: false, NewContext(options));

    /// <inheritdoc />
    public TDestination Map<TDestination>(object? source)
    {
        if (source is null)
            return MapNull<TDestination>(typeof(object), InitialContext());

        var runtime = source.GetType();
        var ctx = InitialContext();
        if (configuration.TryResolveRuntimePlan(runtime, typeof(TDestination), out var plan) && plan.SupportsCompiledExecution)
            return (TDestination)plan.GetOrCompileBoxed()(source, null, false, 0, ctx)!;

        if (configuration.TryGetOrCompileDynamicPlan(runtime, typeof(TDestination), out var dynPlan))
            return (TDestination)dynPlan.Boxed(source, null, false, 0, ctx)!;

        return (TDestination)ConvertValue(source, runtime, typeof(TDestination), null, 0, ctx, TypeDetails.Get(typeof(TDestination)), null)!;
    }

    /// <inheritdoc />
    public TDestination Map<TSource, TDestination>(TSource source) =>
        MapTypedCore<TSource, TDestination>(source, default!, hasExisting: false, InitialContext());

    /// <inheritdoc />
    public TDestination Map<TSource, TDestination>(TSource source, TDestination destination) =>
        MapTypedCore(source, destination, hasExisting: true, InitialContext());

    /// <inheritdoc />
    public TDestination Map<TDestination>(object? source, Action<IMappingOperationOptions<object, TDestination>> options)
    {
        var ctx = NewContext(options);
        if (source is null)
            return MapNull<TDestination>(typeof(object), ctx);

        var runtime = source.GetType();
        if (configuration.TryResolveRuntimePlan(runtime, typeof(TDestination), out var plan) && plan.SupportsCompiledExecution)
            return (TDestination)plan.GetOrCompileBoxed()(source, null, false, 0, ctx)!;

        if (configuration.TryGetOrCompileDynamicPlan(runtime, typeof(TDestination), out var dynPlan))
            return (TDestination)dynPlan.Boxed(source, null, false, 0, ctx)!;

        return (TDestination)ConvertValue(source, runtime, typeof(TDestination), null, 0, ctx, TypeDetails.Get(typeof(TDestination)), null)!;
    }

    /// <inheritdoc />
    public override TDestination Map<TSource, TDestination>(TSource source, TDestination destination, Action<IMappingOperationOptions<TSource, TDestination>> options) =>
        MapTypedCore(source, destination, hasExisting: true, NewContext(options));

    /// <inheritdoc />
    public object Map(object? source, Type sourceType, Type destinationType) =>
        MapRuntime(source, null, hasExisting: false, sourceType, destinationType, InitialContext())!;

    /// <inheritdoc />
    public object Map(object? source, object? destination, Type sourceType, Type destinationType) =>
        MapRuntime(source, destination, hasExisting: true, sourceType, destinationType, InitialContext())!;

    /// <inheritdoc />
    public object Map(object? source, Type sourceType, Type destinationType, Action<IMappingOperationOptions<object, object>> opts) =>
        MapRuntime(source, null, hasExisting: false, sourceType, destinationType, NewContext(opts))!;

    /// <inheritdoc />
    public object Map(object? source, object? destination, Type sourceType, Type destinationType, Action<IMappingOperationOptions<object, object>> opts) =>
        MapRuntime(source, destination, hasExisting: true, sourceType, destinationType, NewContext(opts))!;

    private object? MapRuntime(
        object? source,
        object? destination,
        bool hasExisting,
        Type sourceType,
        Type destinationType,
        ResolutionContext context)
    {
        ArgumentNullException.ThrowIfNull(sourceType);
        ArgumentNullException.ThrowIfNull(destinationType);

        if (source is null)
        {
            var dstDetails = TypeDetails.Get(destinationType);
            if (dstDetails.CollectionKind != CollectionKind.None)
                return MapCollection(null, dstDetails, sourceType, 0, context);
            return hasExisting && destination is not null
                ? destination
                : (destinationType.IsValueType ? Activator.CreateInstance(destinationType) : null);
        }

        var runtime = source.GetType();
        if (configuration.TryResolveRuntimePlan(runtime, destinationType, out var plan) && plan.SupportsCompiledExecution)
            return plan.GetOrCompileBoxed()(source, destination, hasExisting, 0, context);

        if (!ReferenceEquals(runtime, sourceType) &&
            configuration.TryResolveRuntimePlan(sourceType, destinationType, out var declaredPlan) &&
            declaredPlan.SupportsCompiledExecution)
            return declaredPlan.GetOrCompileBoxed()(source, destination, hasExisting, 0, context);

        if (configuration.TryGetOrCompileDynamicPlan(runtime, destinationType, out var dynPlan))
            return dynPlan.Boxed(source, destination, hasExisting, 0, context);

        return ConvertValue(source, sourceType, destinationType, hasExisting ? destination : null, 0, context, TypeDetails.Get(destinationType), null);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private TDestination MapTypedCore<TSource, TDestination>(
        TSource source,
        TDestination destination,
        bool hasExisting,
        ResolutionContext context)
    {
        if (source is null)
            return hasExisting && destination is not null ? destination : MapNull<TDestination>(typeof(TSource), context);

        var runtime = typeof(TSource).IsValueType || typeof(TSource).IsSealed
            ? typeof(TSource)
            : source.GetType();

        if (ReferenceEquals(runtime, typeof(TSource)) &&
            configuration.TryPlan(new Pair(typeof(TSource), typeof(TDestination)), out var exactPlan) &&
            exactPlan.SupportsCompiledExecution)
        {
            return exactPlan.GetOrCompileTyped<TSource, TDestination>()(source, destination, hasExisting, 0, context);
        }

        if (configuration.TryResolveRuntimePlan(runtime, typeof(TDestination), out var polyPlan) &&
            polyPlan.SupportsCompiledExecution)
        {
            return (TDestination)polyPlan.GetOrCompileBoxed()(source, destination, hasExisting, 0, context)!;
        }

        if (!ReferenceEquals(runtime, typeof(TSource)) &&
            configuration.TryPlan(new Pair(typeof(TSource), typeof(TDestination)), out var declaredPlan) &&
            declaredPlan.SupportsCompiledExecution)
        {
            return declaredPlan.GetOrCompileTyped<TSource, TDestination>()(source, destination, hasExisting, 0, context);
        }

        if (configuration.TryGetOrCompileDynamicPlan(runtime, typeof(TDestination), out var dynPlan))
        {
            if (ReferenceEquals(runtime, typeof(TSource)))
                return Unsafe.As<Func<TSource, TDestination, bool, int, ResolutionContext, TDestination>>(dynPlan.Typed)(
                    source, destination, hasExisting, 0, context);
            return (TDestination)dynPlan.Boxed(source, destination, hasExisting, 0, context)!;
        }

        return (TDestination)ConvertValue(
            source, typeof(TSource), typeof(TDestination),
            hasExisting ? destination : null, 0, context,
            TypeDetails.Get(typeof(TDestination)), null)!;
    }

    private TDestination MapNull<TDestination>(Type declaredSource, ResolutionContext context)
    {
        var details = TypeDetails.Get(typeof(TDestination));
        if (details.CollectionKind != CollectionKind.None)
        {
            if (configuration.DefaultAllowNullCollections) return default!;
            return (TDestination)MapCollection(null, details, declaredSource, 0, context)!;
        }
        return default!;
    }

    internal static TDestination MapMemberPolymorphic<TSource, TDestination>(
        MapperConfiguration configuration,
        MappingPlan? declaredPlan,
        TSource source,
        int depth,
        ResolutionContext context,
        bool skipListItems)
    {
        if (depth > 64) CompiledPlanBuilder.ThrowDepthExceeded();
        if (source is null)
        {
            var dstDetails = TypeDetails.Get(typeof(TDestination));
            if (dstDetails.CollectionKind != CollectionKind.None)
                return (TDestination)MapCollectionStatic(configuration, null, dstDetails, typeof(TSource), depth, context)!;
            return default!;
        }

        var runtime = source.GetType();
        if (configuration.TryResolveRuntimePlan(runtime, typeof(TDestination), out var runtimePlan) &&
            runtimePlan.SupportsCompiledExecution)
        {
            return (TDestination)runtimePlan.GetOrCompileBoxed()(source, null, false, depth, context)!;
        }

        if (declaredPlan is not null && declaredPlan.SupportsCompiledExecution)
            return declaredPlan.GetOrCompileTyped<TSource, TDestination>()(source, default!, false, depth, context);

        return ConvertDynamic<TDestination>(configuration, source, typeof(TSource), depth, context, skipListItems, mayUsePlan: true);
    }

    internal static TDestination ConvertDynamic<TDestination>(
        MapperConfiguration configuration,
        object? source,
        Type declared,
        int depth,
        ResolutionContext context,
        bool skipListItems,
        bool mayUsePlan)
    {
        var result = ConvertValueStatic(
            configuration, source, declared, typeof(TDestination), null, depth, context,
            TypeDetails.Get(typeof(TDestination)), null, skipListItems, mayUsePlan);
        return result is null ? default! : (TDestination)result;
    }

    private ResolutionContext NewContext<TSource, TDestination>(Action<IMappingOperationOptions<TSource, TDestination>> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var options = new OperationOptions<TSource, TDestination>();
        configure(options);
        return new ResolutionContext(
            options.Items,
            serviceCtor: options.ServiceCtor ?? serviceCtor,
            perCallBeforeMap: options.BeforeMapAction,
            perCallAfterMap: options.AfterMapAction,
            mapper: this,
            state: options.State);
    }

    internal static Type? EnumerableElement(Type type) => TypeDetails.Get(type).EnumerableElementType;
    internal static Type? CollectionElement(Type type) => TypeDetails.Get(type).ElementType;

    private object? ConvertValue(object? source, Type declared, Type destination, object? existing,
        int depth, ResolutionContext context, TypeDetails dstDetails, DepthFrame? frame,
        bool skipListItems = false, bool mayUsePlan = true) =>
        ConvertValueStatic(configuration, source, declared, destination, existing, depth, context, dstDetails, frame, skipListItems, mayUsePlan);

    private static object? ConvertValueStatic(
        MapperConfiguration configuration,
        object? source,
        Type declared,
        Type destination,
        object? existing,
        int depth,
        ResolutionContext context,
        TypeDetails dstDetails,
        DepthFrame? frame,
        bool skipListItems,
        bool mayUsePlan)
    {
        if (depth > 64) CompiledPlanBuilder.ThrowDepthExceeded();
        if (source is null)
        {
            if (dstDetails.CollectionKind != CollectionKind.None)
                return MapCollectionStatic(configuration, null, dstDetails, declared, depth, context);
            return existing ?? (destination.IsValueType ? Activator.CreateInstance(destination) : null);
        }

        var runtime = source.GetType();
        var pair = new Pair(runtime, destination);
        if (mayUsePlan && (configuration.TryResolveRuntimePlan(runtime, destination, out var plan) ||
            (!ReferenceEquals(runtime, declared) && configuration.TryResolveRuntimePlan(declared, destination, out plan))))
        {
            if (plan.SupportsCompiledExecution && frame is null)
                return plan.GetOrCompileBoxed()(source, existing, existing is not null, depth, context);

            var atDepthLimit = false;
            if (plan.DepthLimit > 0)
            {
                var visits = DepthFrame.Count(frame, plan);
                if (visits >= plan.DepthLimit)
                    return destination.IsValueType ? Activator.CreateInstance(destination) : null;

                frame = new(plan, visits + 1, frame);
                atDepthLimit = frame.Visits == plan.DepthLimit;
                depth = 0;
            }
            var target = existing ?? CreateDestination(destination);
            foreach (var binding in plan.Bindings)
            {
                if (binding.CoveredByConstructor) continue;
                var (property, rule, mayUseMemberPlan, _) = binding;
                if (rule?.Read is null || rule.IsIgnored) continue;
                try
                {
                    var propDstDetails = TypeDetails.Get(property.PropertyType);
                    var value = ConvertValueStatic(configuration, rule.Read(source, target, property, context),
                        rule.SourceType, property.PropertyType, null, depth + 1, context, propDstDetails, frame,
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

        if (dstDetails.CollectionKind != CollectionKind.None && source is IEnumerable collection && source is not string)
        {
            var effective = skipListItems && dstDetails.CollectionKind != CollectionKind.Array ? null : collection;
            return MapCollectionStatic(configuration, effective, dstDetails, declared, depth, context);
        }

        if (destination.IsInstanceOfType(source))
            return source;

        var converted = TryConvertDynamicFallback(source, runtime, destination);
        if (converted.Matched)
            return converted.Value;

        throw new AutoMapperMappingException($"No map for {pair}. Use CreateMap to register it.");
    }

    private static (bool Matched, object? Value) TryConvertDynamicFallback(object source, Type sourceType, Type destinationType)
    {
        var dstUnderlying = Nullable.GetUnderlyingType(destinationType);
        var targetCore = dstUnderlying ?? destinationType;
        if (targetCore.IsInstanceOfType(source))
            return (true, source);

        if (targetCore == typeof(string))
            return (true, source.ToString());

        if (source is string s)
        {
            if (targetCore.IsEnum)
                return (true, string.IsNullOrEmpty(s) ? Activator.CreateInstance(targetCore) : Enum.Parse(targetCore, s, ignoreCase: true));
            if (targetCore == typeof(Guid))
                return (true, string.IsNullOrEmpty(s) ? default(Guid) : Guid.Parse(s));
        }

        if (sourceType.IsEnum && targetCore.IsEnum)
        {
            var name = Enum.GetName(sourceType, source);
            if (name is not null && Enum.TryParse(targetCore, name, ignoreCase: true, out var parsed))
                return (true, parsed);
            return (true, Enum.ToObject(targetCore, System.Convert.ToInt64(source)));
        }

        return (false, null);
    }

    private static object CreateDestination(Type destination)
    {
        try { return Activator.CreateInstance(destination)!; }
        catch (Exception ex) { throw new AutoMapperMappingException($"Cannot construct {destination.Name}; provide a public parameterless constructor.", ex); }
    }

    private object? MapCollection(IEnumerable? source, TypeDetails dstDetails, Type declared,
        int depth, ResolutionContext context) =>
        MapCollectionStatic(configuration, source, dstDetails, declared, depth, context);

    private static object? MapCollectionStatic(MapperConfiguration configuration, IEnumerable? source, TypeDetails dstDetails, Type declared,
        int depth, ResolutionContext context)
    {
        if (dstDetails.CollectionKind == CollectionKind.Dictionary &&
            dstDetails.KeyType is { } keyType && dstDetails.ValueType is { } valueType)
        {
            var dict = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(keyType, valueType))!;
            if (source is not null)
            {
                var keyDetails = TypeDetails.Get(keyType);
                var valDetails = TypeDetails.Get(valueType);
                foreach (var entry in source)
                {
                    if (entry is DictionaryEntry de)
                    {
                        var k = ConvertValueStatic(configuration, de.Key, de.Key.GetType(), keyType, null, depth + 1, context, keyDetails, null, false, true)!;
                        var v = ConvertValueStatic(configuration, de.Value, de.Value?.GetType() ?? typeof(object), valueType, null, depth + 1, context, valDetails, null, false, true);
                        dict[k] = v;
                    }
                    else
                    {
                        var entryType = entry.GetType();
                        var kObj = entryType.GetProperty("Key")!.GetValue(entry)!;
                        var vObj = entryType.GetProperty("Value")!.GetValue(entry);
                        var k = ConvertValueStatic(configuration, kObj, kObj.GetType(), keyType, null, depth + 1, context, keyDetails, null, false, true)!;
                        var v = ConvertValueStatic(configuration, vObj, vObj?.GetType() ?? typeof(object), valueType, null, depth + 1, context, valDetails, null, false, true);
                        dict[k] = v;
                    }
                }
            }
            return dict;
        }

        var element = dstDetails.ElementType!;
        if (dstDetails.CollectionKind == CollectionKind.HashSet)
        {
            var set = Activator.CreateInstance(typeof(HashSet<>).MakeGenericType(element))!;
            if (source is not null)
            {
                var addMethod = set.GetType().GetMethod("Add", [element])!;
                var sourceElement = TypeDetails.Get(declared).EnumerableElementType ?? typeof(object);
                var elemDetails = TypeDetails.Get(element);
                foreach (var value in source)
                {
                    var mapped = ConvertValueStatic(configuration, value, sourceElement, element, null, depth + 1, context, elemDetails, null, false, true);
                    addMethod.Invoke(set, [mapped]);
                }
            }
            return set;
        }

        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(element))!;
        var srcElem = TypeDetails.Get(declared).EnumerableElementType ?? typeof(object);
        if (source is not null)
        {
            var nestedDetails = TypeDetails.Get(element);
            foreach (var value in source)
                list.Add(ConvertValueStatic(configuration, value, srcElem, element, null, depth + 1, context, nestedDetails, null, false, true));
        }

        if (dstDetails.CollectionKind == CollectionKind.Array)
        {
            var array = Array.CreateInstance(element, list.Count);
            list.CopyTo(array, 0);
            return array;
        }

        if (dstDetails.CollectionKind == CollectionKind.CustomCollection)
        {
            var custom = Activator.CreateInstance(dstDetails.Type)!;
            var addMethod = dstDetails.Type.GetMethod("Add", [element])!;
            foreach (var item in list)
                addMethod.Invoke(custom, [item]);
            return custom;
        }

        return list;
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
}
