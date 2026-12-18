using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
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

    /// <summary>Creates a new <see cref="IMapper"/> using a custom service factory.</summary>
    IMapper CreateMapper(Func<Type, object> serviceCtor) => CreateMapper();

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

    internal sealed record Binding(
        PropertyInfo Target,
        MemberRule? Rule,
        bool MayUsePlan,
        bool CoveredByConstructor = false)
    {
        public Type? CollectionElement { get; } = Rule?.Read is not null
            ? TypeDetails.Get(Target.PropertyType).ElementType
            : null;
    }

    internal sealed record PathBinding(
        PropertyInfo[] Path,
        string PathKey,
        MemberRule Rule,
        Delegate? PathCondition);

    internal sealed record CtorArgBinding(
        ParameterInfo Parameter,
        Type SourceType,
        string Description,
        LambdaExpression? SourceExpression,
        Delegate? ContextualDelegate,
        bool IsDefaultValue,
        object? DefaultValue);

    internal sealed record ConstructorPlan(
        ConstructorInfo? Constructor,
        CtorArgBinding[] Arguments,
        HashSet<string> CoveredProperties,
        bool IsSatisfied,
        string? FailureReason);

    internal sealed record CompiledPlanDelegates(
        Delegate Typed,
        Func<object, object?, bool, int, ResolutionContext, object?> Boxed);

    internal sealed class MappingPlan
    {
        private readonly MapperConfiguration owner;
        private readonly Lazy<CompiledPlanDelegates>? compiledLazy;
        private Delegate? fastTyped;
        private Func<object, object?, bool, int, ResolutionContext, object?>? fastBoxed;
        private Delegate? fastNew;

        public MappingPlan(
            MapperConfiguration owner,
            Pair pair,
            MemberList memberList,
            Binding[] bindings,
            PathBinding[] pathBindings,
            HashSet<string> pathCoveredRootProperties,
            HashSet<string> ignoredSourceMembers,
            ConstructorPlan? constructorPlan,
            LambdaExpression? constructUsingExpression,
            Delegate? constructUsingDelegate,
            Delegate? typeConverterDelegate,
            byte typeConverterArity,
            object? typeConverterInstance,
            Type? typeConverterType,
            Action<object, object, ResolutionContext>[] beforeMapActions,
            Delegate[] typedBeforeMapActions,
            Type[] beforeMapServiceTypes,
            Action<object, object, ResolutionContext>[] afterMapActions,
            Delegate[] typedAfterMapActions,
            Type[] afterMapServiceTypes,
            int depthLimit,
            bool preserveReferences,
            bool hasIncludedDerived,
            bool allowNullCollections,
            bool allowNullDestinationValues,
            bool disableCtorValidation,
            Func<PropertyInfo, bool>? shouldMapProperty)
        {
            this.owner = owner;
            Pair = pair;
            MemberList = memberList;
            Bindings = bindings;
            PathBindings = pathBindings;
            PathCoveredRootProperties = pathCoveredRootProperties;
            IgnoredSourceMembers = ignoredSourceMembers;
            ConstructorPlan = constructorPlan;
            ConstructUsingExpression = constructUsingExpression;
            ConstructUsingDelegate = constructUsingDelegate;
            TypeConverterDelegate = typeConverterDelegate;
            TypeConverterArity = typeConverterArity;
            TypeConverterInstance = typeConverterInstance;
            TypeConverterType = typeConverterType;
            BeforeMapActions = beforeMapActions;
            TypedBeforeMapActions = typedBeforeMapActions;
            BeforeMapServiceTypes = beforeMapServiceTypes;
            AfterMapActions = afterMapActions;
            TypedAfterMapActions = typedAfterMapActions;
            AfterMapServiceTypes = afterMapServiceTypes;
            DepthLimit = depthLimit;
            PreserveReferences = preserveReferences;
            HasIncludedDerived = hasIncludedDerived;
            AllowNullCollections = allowNullCollections;
            AllowNullDestinationValues = allowNullDestinationValues;
            DisableCtorValidation = disableCtorValidation;
            ShouldMapProperty = shouldMapProperty;

            if (RuntimeFeature.IsDynamicCodeSupported)
                compiledLazy = new Lazy<CompiledPlanDelegates>(BuildDelegates, LazyThreadSafetyMode.ExecutionAndPublication);
        }

        public Pair Pair { get; }
        public MemberList MemberList { get; }
        public Binding[] Bindings { get; }
        public PathBinding[] PathBindings { get; }
        public HashSet<string> PathCoveredRootProperties { get; }
        public HashSet<string> IgnoredSourceMembers { get; }
        public ConstructorPlan? ConstructorPlan { get; }
        public LambdaExpression? ConstructUsingExpression { get; }
        public Delegate? ConstructUsingDelegate { get; }
        public Delegate? TypeConverterDelegate { get; }
        public byte TypeConverterArity { get; }
        public object? TypeConverterInstance { get; }
        public Type? TypeConverterType { get; }
        public Action<object, object, ResolutionContext>[] BeforeMapActions { get; }
        public Delegate[] TypedBeforeMapActions { get; }
        public Type[] BeforeMapServiceTypes { get; }
        public Action<object, object, ResolutionContext>[] AfterMapActions { get; }
        public Delegate[] TypedAfterMapActions { get; }
        public Type[] AfterMapServiceTypes { get; }
        public int DepthLimit { get; }
        public bool PreserveReferences { get; }
        public bool HasIncludedDerived { get; }
        public bool AllowNullCollections { get; }
        public bool AllowNullDestinationValues { get; }
        public bool DisableCtorValidation { get; }
        public Func<PropertyInfo, bool>? ShouldMapProperty { get; }

        public bool HasTypeConverter =>
            TypeConverterDelegate is not null || TypeConverterInstance is not null || TypeConverterType is not null;

        public bool HasCustomConstruction =>
            ConstructUsingExpression is not null || ConstructUsingDelegate is not null;

        public bool HasConfiguredHooks =>
            BeforeMapActions.Length > 0 || TypedBeforeMapActions.Length > 0 || BeforeMapServiceTypes.Length > 0 ||
            AfterMapActions.Length > 0 || TypedAfterMapActions.Length > 0 || AfterMapServiceTypes.Length > 0;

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
        public Func<TSource, ResolutionContext, TDestination> GetOrCompileFastNew<TSource, TDestination>()
        {
            var cached = Volatile.Read(ref fastNew);
            if (cached is not null)
                return Unsafe.As<Func<TSource, ResolutionContext, TDestination>>(cached);

            var built = CompiledPlanBuilder.BuildFastNewTyped<TSource, TDestination>(owner, this);
            var existing = Interlocked.CompareExchange(ref fastNew, built, null);
            return Unsafe.As<Func<TSource, ResolutionContext, TDestination>>(existing ?? built);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Func<object, object?, bool, int, ResolutionContext, object?> GetOrCompileBoxed() =>
            Volatile.Read(ref fastBoxed) ?? compiledLazy!.Value.Boxed;

        public void CompileEagerly()
        {
            if (compiledLazy is not null)
                _ = compiledLazy.Value;
        }
    }

    private readonly FrozenDictionary<Pair, MappingPlan> plans;
    private readonly FrozenDictionary<Pair, MappingPlan> polymorphicDispatch;
    private readonly FrozenSet<Type> mappedDestinations;
    private readonly Dictionary<Type, List<Type>> polymorphicSourcesByDestination = [];
    private readonly ConcurrentDictionary<Pair, CompiledPlanDelegates?> dynamicPlans = new(PairComparer.Instance);

    internal FrozenDictionary<Pair, MappingPlan> Plans => plans;
    internal FrozenDictionary<Pair, MappingPlan> PolymorphicDispatch => polymorphicDispatch;
    internal bool RequiresCallContext { get; }
    internal bool DefaultAllowNullCollections { get; }
    internal Func<Type, object>? DefaultServiceCtor { get; }

    /// <summary>Initializes a new <see cref="MapperConfiguration"/> from the specified configuration delegate.</summary>
    public MapperConfiguration(Action<IMapperConfigurationExpression> configure)
        : this(BuildExpression(configure))
    {
    }

    /// <summary>Initializes a new <see cref="MapperConfiguration"/> from an existing <see cref="MapperConfigurationExpression"/>.</summary>
    public MapperConfiguration(MapperConfigurationExpression configurationExpression)
    {
        ArgumentNullException.ThrowIfNull(configurationExpression);
        DefaultServiceCtor = configurationExpression.ServiceCtor;
        DefaultAllowNullCollections = configurationExpression.AllowNullCollections ?? false;
        configurationExpression.PrepareDefinitions();

        var destSet = new HashSet<Type>(configurationExpression.Definitions.Count);
        foreach (var definition in configurationExpression.Definitions)
            destSet.Add(definition.Destination);
        mappedDestinations = destSet.ToFrozenSet();

        var planDict = new Dictionary<Pair, MappingPlan>(configurationExpression.Definitions.Count, PairComparer.Instance);
        var anyMaxDepth = false;
        var anyPreserveReferences = false;

        foreach (var definition in configurationExpression.Definitions)
        {
            var pair = new Pair(definition.Source, definition.Destination);
            var dstDetails = TypeDetails.Get(pair.Destination);
            var srcDetails = TypeDetails.Get(pair.Source);

            var allowNullCollections = configurationExpression.EffectiveAllowNullCollections(definition);
            var allowNullDestinationValues = configurationExpression.EffectiveAllowNullDestinationValues(definition);
            var disableCtorMapping = configurationExpression.EffectiveDisableConstructorMapping(definition);
            var shouldMapProperty = configurationExpression.EffectiveShouldMapProperty(definition);
            var globalIgnores = configurationExpression.EffectiveGlobalIgnores(definition);

            var ctorPlan = SelectConstructorPlan(definition, dstDetails, disableCtorMapping);

            var bindings = new Binding[dstDetails.WritableProperties.Length];
            for (var i = 0; i < dstDetails.WritableProperties.Length; i++)
            {
                var target = dstDetails.WritableProperties[i];
                var hasExplicitMemberRule = definition.Rules.TryGetValue(target.Name, out var existingRule) &&
                    (existingRule.HasProducer || existingRule.IsIgnored);
                var coveredByCtor = ctorPlan is not null &&
                    ctorPlan.CoveredProperties.Contains(target.Name) &&
                    !hasExplicitMemberRule;

                var rule = coveredByCtor
                    ? null
                    : Resolve(definition, srcDetails, target, globalIgnores, shouldMapProperty);

                var mayUsePlan = MayTargetAnyPlan(target.PropertyType);
                bindings[i] = new Binding(target, rule, mayUsePlan, coveredByCtor);
            }

            if (bindings.Length > 1)
                bindings = bindings.OrderBy(b => b.Rule?.MappingOrder ?? 0).ToArray();

            var pathBindings = new PathBinding[definition.PathRules.Count];
            var pathRoots = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < definition.PathRules.Count; i++)
            {
                var pr = definition.PathRules[i];
                pathBindings[i] = new PathBinding(pr.Path, pr.PathKey, pr.Rule, pr.PathCondition);
                pathRoots.Add(pr.Path[0].Name);
            }

            if (definition.DepthLimit > 0)
                anyMaxDepth = true;
            if (definition.PreserveReferencesFlag)
                anyPreserveReferences = true;

            var plan = new MappingPlan(
                this,
                pair,
                definition.MemberList,
                bindings,
                pathBindings,
                pathRoots,
                new HashSet<string>(definition.IgnoredSourceMembers, StringComparer.Ordinal),
                ctorPlan,
                definition.ConstructUsingExpression,
                definition.ConstructUsingDelegate,
                definition.TypeConverterDelegate,
                definition.TypeConverterArity,
                definition.TypeConverterInstance,
                definition.TypeConverterType,
                definition.BeforeMapActions.ToArray(),
                definition.TypedBeforeMapActions.ToArray(),
                definition.BeforeMapServiceTypes.ToArray(),
                definition.AfterMapActions.ToArray(),
                definition.TypedAfterMapActions.ToArray(),
                definition.AfterMapServiceTypes.ToArray(),
                definition.DepthLimit,
                definition.PreserveReferencesFlag,
                definition.IncludedDerivedPairs.Count > 0,
                allowNullCollections,
                allowNullDestinationValues,
                definition.DisableCtorValidationFlag,
                shouldMapProperty);

            if (!planDict.TryAdd(pair, plan))
                throw new AutoMapperConfigurationException($"Duplicate map: {pair}.");

            if (!polymorphicSourcesByDestination.TryGetValue(pair.Destination, out var srcList))
            {
                srcList = [];
                polymorphicSourcesByDestination[pair.Destination] = srcList;
            }
            srcList.Add(pair.Source);
        }

        // Build transitive Include polymorphic dispatch table.
        var defByPair = new Dictionary<Pair, MapDefinition>(configurationExpression.Definitions.Count, PairComparer.Instance);
        foreach (var def in configurationExpression.Definitions)
            defByPair[new Pair(def.Source, def.Destination)] = def;

        var polyDict = new Dictionary<Pair, MappingPlan>(PairComparer.Instance);
        foreach (var baseDef in configurationExpression.Definitions)
        {
            if (baseDef.IncludedDerivedPairs.Count == 0) continue;
            var closure = new HashSet<(Type Source, Type Destination)>();
            var queue = new Queue<(Type Source, Type Destination)>(baseDef.IncludedDerivedPairs);
            while (queue.Count > 0)
            {
                var next = queue.Dequeue();
                if (!closure.Add(next)) continue;
                if (defByPair.TryGetValue(new Pair(next.Source, next.Destination), out var nextDef))
                {
                    foreach (var deeper in nextDef.IncludedDerivedPairs)
                        queue.Enqueue(deeper);
                }
            }

            foreach (var (derivedSrc, derivedDst) in closure)
            {
                if (planDict.TryGetValue(new Pair(derivedSrc, derivedDst), out var derivedPlan))
                {
                    var key = new Pair(derivedSrc, baseDef.Destination);
                    if (!planDict.ContainsKey(key))
                        polyDict[key] = derivedPlan;
                }
            }
        }

        plans = planDict.ToFrozenDictionary(PairComparer.Instance);
        polymorphicDispatch = polyDict.ToFrozenDictionary(PairComparer.Instance);
        RequiresCallContext = anyMaxDepth || anyPreserveReferences;
    }

    private static MapperConfigurationExpression BuildExpression(Action<IMapperConfigurationExpression> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var expr = new MapperConfigurationExpression();
        configure(expr);
        return expr;
    }

    private static ConstructorPlan? SelectConstructorPlan(
        MapDefinition definition,
        TypeDetails dstDetails,
        bool disableCtorMapping)
    {
        if (definition.TypeConverterDelegate is not null ||
            definition.TypeConverterInstance is not null ||
            definition.TypeConverterType is not null ||
            definition.ConstructUsingExpression is not null ||
            definition.ConstructUsingDelegate is not null ||
            disableCtorMapping)
        {
            return null;
        }

        if (dstDetails.CanConstructWithParameterlessCtor && definition.CtorParamRules.Count == 0)
            return null;

        ConstructorPlan? bestPartial = null;
        foreach (var ctor in dstDetails.PublicConstructors)
        {
            var parameters = ctor.GetParameters();
            if (parameters.Length == 0 && definition.CtorParamRules.Count == 0)
                return null;

            if (definition.CtorParamRules.Count > 0)
            {
                var allConfiguredFound = true;
                foreach (var key in definition.CtorParamRules.Keys)
                {
                    if (!parameters.Any(p => string.Equals(p.Name, key, StringComparison.OrdinalIgnoreCase)))
                    {
                        allConfiguredFound = false;
                        break;
                    }
                }
                if (!allConfiguredFound) continue;
            }

            var args = new CtorArgBinding[parameters.Length];
            var covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var satisfied = true;
            string? failure = null;

            for (var i = 0; i < parameters.Length; i++)
            {
                var p = parameters[i];
                var pName = p.Name ?? $"arg{i}";

                if (definition.CtorParamRules.TryGetValue(pName, out var explicitCtor))
                {
                    var srcType = explicitCtor.SourceExpression?.ReturnType
                        ?? explicitCtor.ContextualDelegate?.Method.ReturnType
                        ?? p.ParameterType;
                    args[i] = new CtorArgBinding(
                        p, srcType, $"ctor({pName})",
                        explicitCtor.SourceExpression, explicitCtor.ContextualDelegate,
                        false, null);
                    covered.Add(pName);
                }
                else if (FlatteningResolver.TryResolve(definition.Source, pName, ignoreCase: true) is { } flat)
                {
                    args[i] = new CtorArgBinding(
                        p, flat.ResultType, $"ctor({pName}) <- {flat.Description}",
                        flat.Lambda, null, false, null);
                    covered.Add(pName);
                }
                else if (p.HasDefaultValue)
                {
                    args[i] = new CtorArgBinding(
                        p, p.ParameterType, $"ctor({pName} = default)",
                        null, null, true, p.DefaultValue);
                    covered.Add(pName);
                }
                else
                {
                    satisfied = false;
                    failure ??= $"{definition.Source.Name} -> {definition.Destination.Name}: constructor parameter '{pName}' on {definition.Destination.Name} cannot be mapped.";
                }
            }

            var candidate = new ConstructorPlan(ctor, args, covered, satisfied, failure);
            if (satisfied)
                return candidate;

            bestPartial ??= candidate;
        }

        return bestPartial;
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
        if (plans.ContainsKey(new(sourceType, destinationType)) ||
            polymorphicDispatch.ContainsKey(new(sourceType, destinationType)))
            return true;
        return HasPolymorphicSourcePlans(sourceType, destinationType);
    }

    internal bool HasPolymorphicSourcePlans(Type declaredSourceType, Type destinationType)
    {
        if (plans.TryGetValue(new(declaredSourceType, destinationType), out var plan) && plan.HasIncludedDerived)
            return true;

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

    private static MemberRule? Resolve(
        MapDefinition definition,
        TypeDetails sourceDetails,
        PropertyInfo target,
        IReadOnlyList<string> globalIgnores,
        Func<PropertyInfo, bool>? shouldMapProperty)
    {
        MemberRule? modifierOnlyRule = null;
        if (definition.Rules.TryGetValue(target.Name, out var rule))
        {
            if (rule.IsIgnored || rule.HasProducer)
                return rule;
            modifierOnlyRule = rule;
        }

        for (var i = 0; i < globalIgnores.Count; i++)
        {
            if (target.Name.StartsWith(globalIgnores[i], StringComparison.Ordinal))
            {
                return new MemberRule
                {
                    ProducerKind = MemberProducerKind.Ignored,
                    SourceType = typeof(void),
                    Description = "ignored",
                    Read = null
                };
            }
        }

        if (shouldMapProperty is not null && !shouldMapProperty(target))
        {
            return new MemberRule
            {
                ProducerKind = MemberProducerKind.Ignored,
                SourceType = typeof(void),
                Description = "ignored",
                Read = null
            };
        }

        MemberRule? resolved = null;
        if (sourceDetails.ReadablePropertyMap.TryGetValue(target.Name, out var directSource))
        {
            if (shouldMapProperty is null || shouldMapProperty(directSource))
            {
                resolved = new MemberRule
                {
                    ProducerKind = MemberProducerKind.Convention,
                    SourceType = directSource.PropertyType,
                    Description = directSource.Name,
                    ConventionSource = directSource,
                    Read = (value, _, _, _) => directSource.GetValue(value)
                };
            }
        }
        else if (FlatteningResolver.TryResolve(definition.Source, target.Name) is { } flattened)
        {
            if (flattened.Chain.Length == 1 && flattened.Chain[0] is PropertyInfo singleProp)
            {
                if (shouldMapProperty is null || shouldMapProperty(singleProp))
                {
                    resolved = new MemberRule
                    {
                        ProducerKind = MemberProducerKind.Convention,
                        SourceType = singleProp.PropertyType,
                        Description = singleProp.Name,
                        ConventionSource = singleProp,
                        FlattenedChain = flattened.Chain,
                        Read = (value, _, _, _) => singleProp.GetValue(value)
                    };
                }
            }
            else
            {
                var compiled = flattened.Lambda.Compile();
                resolved = new MemberRule
                {
                    ProducerKind = MemberProducerKind.Expression,
                    SourceType = flattened.ResultType,
                    Description = flattened.Description,
                    SourceExpression = flattened.Lambda,
                    FlattenedChain = flattened.Chain,
                    Read = (value, _, _, _) =>
                    {
                        try { return compiled.DynamicInvoke(value); }
                        catch (TargetInvocationException tie) when (tie.InnerException is NullReferenceException) { return null; }
                    }
                };
            }
        }

        if (resolved is not null && modifierOnlyRule is not null)
            resolved.CopyModifiersFrom(modifierOnlyRule);

        return resolved;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryPlan(Pair pair, out MappingPlan plan) => plans.TryGetValue(pair, out plan!);

    internal bool TryGetOrCompileDynamicPlan(
        Type sourceType,
        Type destinationType,
        [NotNullWhen(true)] out CompiledPlanDelegates? delegates)
    {
        if (!RuntimeFeature.IsDynamicCodeSupported)
        {
            delegates = null;
            return false;
        }

        var key = new Pair(sourceType, destinationType);
        if (!dynamicPlans.TryGetValue(key, out delegates))
        {
            delegates = dynamicPlans.GetOrAdd(
                key,
                static (k, self) => CompiledPlanBuilder.TryBuildDynamicPlan(self, k.Source, k.Destination),
                this);
        }
        return delegates is not null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryResolveRuntimePlan(Type runtimeSource, Type destination, out MappingPlan plan)
    {
        var key = new Pair(runtimeSource, destination);
        if (plans.TryGetValue(key, out plan!) || polymorphicDispatch.TryGetValue(key, out plan!))
            return true;

        for (var bt = runtimeSource.BaseType; bt is not null && bt != typeof(object); bt = bt.BaseType)
        {
            var baseKey = new Pair(bt, destination);
            if (plans.TryGetValue(baseKey, out plan!) || polymorphicDispatch.TryGetValue(baseKey, out plan!))
                return true;
        }

        plan = null!;
        return false;
    }

    /// <inheritdoc />
    public IMapper CreateMapper() => new Mapper(this, DefaultServiceCtor);

    /// <inheritdoc />
    public IMapper CreateMapper(Func<Type, object> serviceCtor)
    {
        ArgumentNullException.ThrowIfNull(serviceCtor);
        return new Mapper(this, serviceCtor);
    }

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

        var lines = new List<string>(plan.Bindings.Length + plan.PathBindings.Length + 2);
        if (plan.HasTypeConverter)
            lines.Add($"{pair}: custom type converter");
        else if (plan.HasCustomConstruction)
            lines.Add($"{pair}: custom construction");
        else if (plan.ConstructorPlan is { } cp)
        {
            foreach (var arg in cp.Arguments)
                lines.Add(arg.Description);
        }

        foreach (var b in plan.Bindings)
        {
            if (b.CoveredByConstructor)
            {
                lines.Add($"{b.Target.Name} <- ctor({b.Target.Name})");
                continue;
            }
            lines.Add(b.Rule switch
            {
                null => $"{b.Target.Name}: unmapped — use ForMember with MapFrom or Ignore.",
                { IsIgnored: true } => $"{b.Target.Name}: ignored",
                var rule => $"{b.Target.Name} <- {rule.Description}"
            });
        }

        foreach (var p in plan.PathBindings)
        {
            lines.Add(p.Rule.IsIgnored
                ? $"{p.PathKey}: ignored"
                : $"{p.PathKey} <- {p.Rule.Description}");
        }

        return string.Join(Environment.NewLine, lines);
    }

    /// <inheritdoc />
    public void AssertConfigurationIsValid()
    {
        var problems = new List<string>();
        foreach (var (pair, plan) in plans)
        {
            if (plan.HasTypeConverter)
                continue;

            var dstDetails = TypeDetails.Get(pair.Destination);

            if (!plan.HasCustomConstruction)
            {
                if (plan.ConstructorPlan is { } cp)
                {
                    if (!cp.IsSatisfied && !plan.DisableCtorValidation)
                        problems.Add(cp.FailureReason ?? $"{pair}: constructor parameters could not be mapped.");
                }
                else if (!dstDetails.CanConstructWithParameterlessCtor)
                {
                    problems.Add($"{pair}: a concrete destination with a public parameterless constructor is required.");
                }
            }

            if (plan.MemberList == MemberList.None)
                continue;

            if (plan.MemberList == MemberList.Source)
            {
                var mappedSources = CollectMappedSourceNames(plan);
                foreach (var srcProp in TypeDetails.Get(pair.Source).ReadableProperties)
                {
                    if (plan.IgnoredSourceMembers.Contains(srcProp.Name))
                        continue;
                    if (plan.ShouldMapProperty is not null && !plan.ShouldMapProperty(srcProp))
                        continue;
                    if (!mappedSources.Contains(srcProp.Name))
                        problems.Add($"{pair}: unmapped source member {srcProp.Name}; use ForSourceMember with DoNotValidate or map it.");
                }
                continue;
            }

            foreach (var binding in plan.Bindings)
            {
                var target = binding.Target;
                var rule = binding.Rule;
                if (binding.CoveredByConstructor)
                    continue;
                if (rule is null)
                {
                    if (!plan.PathCoveredRootProperties.Contains(target.Name))
                        problems.Add($"{pair}.{target.Name}: unmapped; use ForMember with MapFrom or Ignore.");
                }
                else if (!rule.IsIgnored && !rule.UsesRuntimeType &&
                    rule.ProducerKind is not (MemberProducerKind.ValueResolver or MemberProducerKind.MemberValueResolver or MemberProducerKind.ValueConverter) &&
                    !CanMap(rule.SourceType, target.PropertyType))
                {
                    problems.Add($"{pair}.{target.Name}: no conversion from {rule.SourceType.Name} to {target.PropertyType.Name}; configure a map or use MapFrom.");
                }
            }
        }
        if (problems.Count > 0) throw new AutoMapperConfigurationException(string.Join(Environment.NewLine, problems));
    }

    private static HashSet<string> CollectMappedSourceNames(MappingPlan plan)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (plan.ConstructorPlan is { } cp)
        {
            foreach (var arg in cp.Arguments)
            {
                if (arg.SourceExpression is not null)
                    CollectExpressionMembers(arg.SourceExpression, names);
            }
        }

        foreach (var b in plan.Bindings)
        {
            if (b.CoveredByConstructor)
            {
                names.Add(b.Target.Name);
                continue;
            }
            if (b.Rule is not { } rule) continue;
            if (rule.ConventionSource is { } cs) names.Add(cs.Name);
            if (rule.FlattenedChain is { Length: > 0 } chain) names.Add(chain[0].Name);
            if (rule.SourceMemberName is not null) names.Add(rule.SourceMemberName.Split('.')[0]);
            if (rule.SourceExpression is not null) CollectExpressionMembers(rule.SourceExpression, names);
        }

        foreach (var p in plan.PathBindings)
        {
            if (p.Rule.SourceExpression is not null)
                CollectExpressionMembers(p.Rule.SourceExpression, names);
        }

        return names;
    }

    private static void CollectExpressionMembers(LambdaExpression lambda, HashSet<string> names)
    {
        var visitor = new RootMemberCollector(lambda.Parameters[0], names);
        visitor.Visit(lambda.Body);
    }

    private sealed class RootMemberCollector(ParameterExpression rootParam, HashSet<string> names) : ExpressionVisitor
    {
        protected override Expression VisitMember(MemberExpression node)
        {
            if (node.Expression == rootParam)
                names.Add(node.Member.Name);
            return base.VisitMember(node);
        }
    }

    private bool CanMap(Type source, Type destination)
    {
        if (plans.ContainsKey(new(source, destination)) || polymorphicDispatch.ContainsKey(new(source, destination)))
            return true;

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
