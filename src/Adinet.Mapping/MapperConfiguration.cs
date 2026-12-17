using System.Collections.Frozen;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace AutoMapper;

/// <summary>Thrown when mapping configuration is invalid or incomplete.</summary>
public class AutoMapperConfigurationException(string message) : Exception(message);

/// <summary>Thrown when mapping fails at runtime.</summary>
public class AutoMapperMappingException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Provides mapper creation and configuration validation.</summary>
public interface IConfigurationProvider
{
    /// <summary>Creates a new <see cref="IMapper"/> using this configuration.</summary>
    IMapper CreateMapper();

    /// <summary>Validates all configured maps and throws <see cref="AutoMapperConfigurationException"/> on errors.</summary>
    void AssertConfigurationIsValid();

    /// <summary>Eagerly compiles all mapping execution plans.</summary>
    void CompileMappings() { }
}

/// <summary>Compiled mapping configuration built from profiles and map expressions.</summary>
public sealed class MapperConfiguration : IConfigurationProvider
{
    internal readonly record struct Pair(Type Source, Type Destination)
    {
        public override string ToString() => $"{Source.Name} -> {Destination.Name}";
    }

    private sealed class PairComparer : IEqualityComparer<Pair>
    {
        public static readonly PairComparer Instance = new();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Pair x, Pair y) =>
            ReferenceEquals(x.Source, y.Source) && ReferenceEquals(x.Destination, y.Destination);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetHashCode(Pair obj) =>
            HashCode.Combine(RuntimeHelpers.GetHashCode(obj.Source), RuntimeHelpers.GetHashCode(obj.Destination));
    }

    internal sealed record Binding(PropertyInfo Target, MemberRule? Rule, bool MayUsePlan)
    {
        public Type? CollectionElement { get; } = Rule?.Read is not null
            ? TypeDetails.Get(Target.PropertyType).ElementType
            : null;
    }

    internal sealed record CompiledPlanDelegates(
        Delegate Typed,
        Func<object, object?, bool, int, ResolutionContext, object?> Boxed);

    internal sealed class MappingPlan
    {
        private readonly MapperConfiguration owner;
        private readonly Lazy<CompiledPlanDelegates>? compiledLazy;
        private Delegate? fastTyped;
        private Func<object, object?, bool, int, ResolutionContext, object?>? fastBoxed;

        public MappingPlan(
            MapperConfiguration owner,
            Pair pair,
            Binding[] bindings,
            Action<object, object, ResolutionContext>[] afterMapActions,
            Delegate[] typedAfterMapActions,
            int depthLimit)
        {
            this.owner = owner;
            Pair = pair;
            Bindings = bindings;
            AfterMapActions = afterMapActions;
            TypedAfterMapActions = typedAfterMapActions;
            DepthLimit = depthLimit;

            if (RuntimeFeature.IsDynamicCodeSupported)
                compiledLazy = new Lazy<CompiledPlanDelegates>(BuildDelegates, LazyThreadSafetyMode.ExecutionAndPublication);
        }

        public Pair Pair { get; }
        public Binding[] Bindings { get; }
        public Action<object, object, ResolutionContext>[] AfterMapActions { get; }
        public Delegate[] TypedAfterMapActions { get; }
        public int DepthLimit { get; }

        public bool SupportsCompiledExecution => compiledLazy is not null;

        private CompiledPlanDelegates BuildDelegates()
        {
            var delegates = CompiledPlanBuilder.Build(owner, this);
            Volatile.Write(ref fastTyped, delegates.Typed);
            Volatile.Write(ref fastBoxed, delegates.Boxed);
            return delegates;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Func<TSource, TDestination, bool, int, ResolutionContext, TDestination> GetOrCompileTyped<TSource, TDestination>()
        {
            var cached = Volatile.Read(ref fastTyped) ?? compiledLazy!.Value.Typed;
            return Unsafe.As<Func<TSource, TDestination, bool, int, ResolutionContext, TDestination>>(cached);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Func<object, object?, bool, int, ResolutionContext, object?> GetOrCompileBoxed()
        {
            return Volatile.Read(ref fastBoxed) ?? compiledLazy!.Value.Boxed;
        }

        public void CompileEagerly()
        {
            if (compiledLazy is not null)
                _ = compiledLazy.Value;
        }
    }

    private readonly FrozenDictionary<Pair, MappingPlan> plans;
    private readonly FrozenSet<Type> mappedDestinations;
    private readonly Dictionary<Type, List<Type>> polymorphicSourcesByDestination = [];

    internal bool RequiresCallContext { get; }

    /// <summary>Initializes a new <see cref="MapperConfiguration"/> from the specified configuration delegate.</summary>
    public MapperConfiguration(Action<IMapperConfigurationExpression> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new ConfigurationBuilder();
        configure(builder);
        builder.ApplyMapRules();

        var destSet = new HashSet<Type>(builder.Definitions.Count);
        foreach (var definition in builder.Definitions)
            destSet.Add(definition.Destination);
        mappedDestinations = destSet.ToFrozenSet();

        var planDict = new Dictionary<Pair, MappingPlan>(builder.Definitions.Count, PairComparer.Instance);
        var anyMaxDepth = false;

        foreach (var definition in builder.Definitions)
        {
            var pair = new Pair(definition.Source, definition.Destination);
            var dstDetails = TypeDetails.Get(pair.Destination);
            var srcDetails = TypeDetails.Get(pair.Source);

            var bindings = new Binding[dstDetails.WritableProperties.Length];
            for (var i = 0; i < dstDetails.WritableProperties.Length; i++)
            {
                var target = dstDetails.WritableProperties[i];
                var rule = Resolve(definition, srcDetails, target);
                var mayUsePlan = MayTargetAnyPlan(target.PropertyType);
                bindings[i] = new Binding(target, rule, mayUsePlan);
            }

            if (definition.DepthLimit > 0)
                anyMaxDepth = true;

            var plan = new MappingPlan(
                this,
                pair,
                bindings,
                definition.AfterMapActions.ToArray(),
                definition.TypedAfterMapActions.ToArray(),
                definition.DepthLimit);

            if (!planDict.TryAdd(pair, plan))
                throw new AutoMapperConfigurationException($"Duplicate map: {pair}.");

            if (!polymorphicSourcesByDestination.TryGetValue(pair.Destination, out var srcList))
            {
                srcList = [];
                polymorphicSourcesByDestination[pair.Destination] = srcList;
            }
            srcList.Add(pair.Source);
        }

        plans = planDict.ToFrozenDictionary(PairComparer.Instance);
        RequiresCallContext = anyMaxDepth;
    }

    private bool MayTargetAnyPlan(Type targetType)
    {
        if (mappedDestinations.Contains(targetType))
            return true;
        if (!targetType.IsSealed && !targetType.IsValueType)
        {
            foreach (var dest in mappedDestinations)
            {
                if (targetType.IsAssignableFrom(dest))
                    return true;
            }
        }
        return false;
    }

    internal bool HasAnyPlanForOrDerived(Type sourceType, Type destinationType)
    {
        if (plans.ContainsKey(new(sourceType, destinationType)))
            return true;
        return HasPolymorphicSourcePlans(sourceType, destinationType);
    }

    internal bool HasPolymorphicSourcePlans(Type declaredSourceType, Type destinationType)
    {
        if (declaredSourceType.IsSealed || declaredSourceType.IsValueType)
            return false;

        if (!polymorphicSourcesByDestination.TryGetValue(destinationType, out var sources))
            return false;

        foreach (var candidateSource in sources)
        {
            if (candidateSource != declaredSourceType && declaredSourceType.IsAssignableFrom(candidateSource))
                return true;
        }
        return false;
    }

    private static MemberRule? Resolve(MapDefinition definition, TypeDetails sourceDetails, PropertyInfo target)
    {
        if (definition.Rules.TryGetValue(target.Name, out var rule))
            return rule;

        if (!sourceDetails.ReadablePropertyMap.TryGetValue(target.Name, out var source))
            return null;

        return new(source.PropertyType, source.Name,
            (value, _, _, _) => source.GetValue(value), ConventionSource: source);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryPlan(Pair pair, out MappingPlan plan) => plans.TryGetValue(pair, out plan!);

    /// <inheritdoc />
    public IMapper CreateMapper() => new Mapper(this);

    /// <inheritdoc />
    public void CompileMappings()
    {
        foreach (var plan in plans.Values)
            plan.CompileEagerly();
    }

    /// <summary>Returns a human-readable diagnostic summary of how each destination member is mapped.</summary>
    public string ExplainMap<TSource, TDestination>()
    {
        var pair = new Pair(typeof(TSource), typeof(TDestination));
        if (!TryPlan(pair, out var plan)) throw new AutoMapperConfigurationException($"No map for {pair}.");
        return string.Join(Environment.NewLine, plan.Bindings.Select(b => b.Rule switch
        {
            null => $"{b.Target.Name}: unmapped — use ForMember with MapFrom or Ignore.",
            { Read: null } => $"{b.Target.Name}: ignored",
            var rule => $"{b.Target.Name} <- {rule.Description}"
        }));
    }

    /// <inheritdoc />
    public void AssertConfigurationIsValid()
    {
        var problems = new List<string>();
        foreach (var (pair, plan) in plans)
        {
            var dstDetails = TypeDetails.Get(pair.Destination);
            if (!dstDetails.CanConstructWithParameterlessCtor)
                problems.Add($"{pair}: a concrete destination with a public parameterless constructor is required.");
            foreach (var (target, rule, _) in plan.Bindings)
            {
                if (rule is null)
                    problems.Add($"{pair}.{target.Name}: unmapped; use ForMember with MapFrom or Ignore.");
                else if (rule.Read is not null && !rule.UsesRuntimeType && !CanMap(rule.SourceType, target.PropertyType))
                    problems.Add($"{pair}.{target.Name}: no conversion from {rule.SourceType.Name} to {target.PropertyType.Name}; configure a map or use MapFrom.");
            }
        }
        if (problems.Count > 0) throw new AutoMapperConfigurationException(string.Join(Environment.NewLine, problems));
    }

    private bool CanMap(Type source, Type destination)
    {
        if (plans.ContainsKey(new(source, destination))) return true;

        var dstDetails = TypeDetails.Get(destination);
        var srcDetails = TypeDetails.Get(source);

        if (dstDetails.CollectionKind == CollectionKind.Dictionary &&
            dstDetails.KeyType is { } dstKey && dstDetails.ValueType is { } dstVal)
        {
            foreach (var iface in source.GetInterfaces().Prepend(source))
            {
                if (iface.IsGenericType)
                {
                    var def = iface.GetGenericTypeDefinition();
                    if (def == typeof(IDictionary<,>) || def == typeof(IReadOnlyDictionary<,>))
                    {
                        var args = iface.GetGenericArguments();
                        return CanMap(args[0], dstKey) && CanMap(args[1], dstVal);
                    }
                }
            }
        }

        if (dstDetails.ElementType is { } target && srcDetails.EnumerableElementType is { } element)
            return CanMap(element, target);

        return BuiltInConversions.CanConvert(source, destination);
    }
}
