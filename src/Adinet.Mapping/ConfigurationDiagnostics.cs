using System.Reflection;
using static AutoMapper.MapperConfiguration;

namespace AutoMapper;

/// <summary>Severity level for diagnostics emitted by <see cref="IConfigurationProvider.AnalyzeConfiguration"/>.</summary>
public enum MappingDiagnosticSeverity
{
    /// <summary>Informational note highlighting implicit conversions worth being aware of.</summary>
    Info,
    /// <summary>Potential runtime risk such as an unguarded reference cycle or precision-losing narrowing conversion.</summary>
    Warning,
    /// <summary>Configuration error that would fail <see cref="IConfigurationProvider.AssertConfigurationIsValid"/>.</summary>
    Error
}

/// <summary>Categorizes findings produced by <see cref="IConfigurationProvider.AnalyzeConfiguration"/>.</summary>
public enum MappingDiagnosticCode
{
    /// <summary>Destination property is unmapped and not ignored.</summary>
    UnmappedDestinationMember,
    /// <summary>Source property is unmapped when validating <see cref="MemberList.Source"/>.</summary>
    UnmappedSourceMember,
    /// <summary>Destination type has no satisfied parameterized or parameterless constructor.</summary>
    MissingConstructor,
    /// <summary>No built-in conversion or configured map bridges the source and destination member types.</summary>
    IncompatibleMemberConversion,
    /// <summary>Strongly connected object/collection dependency cycle lacks <c>PreserveReferences</c> or <c>MaxDepth</c>.</summary>
    UnguardedReferenceCycle,
    /// <summary>Numeric or enum conversion may truncate magnitude or precision at runtime.</summary>
    NarrowingConversion,
    /// <summary>Nullable source value maps to a non-nullable value type without <c>NullSubstitute</c>.</summary>
    NullableToNonNullableValue,
    /// <summary>String source value is parsed at runtime into a structured or numeric type.</summary>
    RuntimeStringParsing
}

/// <summary>Describes a single diagnostic finding produced for a configured mapping.</summary>
/// <param name="Code">Diagnostic identifier.</param>
/// <param name="Severity">Diagnostic severity.</param>
/// <param name="SourceType">Source type of the affected map.</param>
/// <param name="DestinationType">Destination type of the affected map.</param>
/// <param name="MemberName">Affected member or parameter name, or <see langword="null"/> for map-level findings.</param>
/// <param name="Message">Human-readable description of the finding.</param>
public sealed record MappingDiagnostic(
    MappingDiagnosticCode Code,
    MappingDiagnosticSeverity Severity,
    Type SourceType,
    Type DestinationType,
    string? MemberName,
    string Message);

/// <summary>Aggregated result returned by <see cref="IConfigurationProvider.AnalyzeConfiguration"/>.</summary>
public sealed class ConfigurationAnalysisReport
{
    internal ConfigurationAnalysisReport(IReadOnlyList<MappingDiagnostic> diagnostics)
    {
        Diagnostics = diagnostics;

        var errors = new List<MappingDiagnostic>();
        var warnings = new List<MappingDiagnostic>();
        foreach (var d in diagnostics)
        {
            if (d.Severity == MappingDiagnosticSeverity.Error)
                errors.Add(d);
            else if (d.Severity == MappingDiagnosticSeverity.Warning)
                warnings.Add(d);
        }

        Errors = errors;
        Warnings = warnings;
    }

    /// <summary>All diagnostics ordered deterministically by severity, map pair, code, and member.</summary>
    public IReadOnlyList<MappingDiagnostic> Diagnostics { get; }

    /// <summary>All diagnostics with <see cref="MappingDiagnosticSeverity.Error"/>.</summary>
    public IReadOnlyList<MappingDiagnostic> Errors { get; }

    /// <summary>All diagnostics with <see cref="MappingDiagnosticSeverity.Warning"/>.</summary>
    public IReadOnlyList<MappingDiagnostic> Warnings { get; }

    /// <summary>Indicates whether any configuration errors were detected.</summary>
    public bool HasErrors => Errors.Count > 0;

    /// <summary>Indicates whether any preventive warnings were detected.</summary>
    public bool HasWarnings => Warnings.Count > 0;

    /// <summary>Throws <see cref="AutoMapperConfigurationException"/> when <see cref="HasErrors"/> is <see langword="true"/>.</summary>
    public void ThrowIfErrors()
    {
        if (Errors.Count == 0)
            return;

        var messages = new string[Errors.Count];
        for (var i = 0; i < Errors.Count; i++)
            messages[i] = Errors[i].Message;

        throw new AutoMapperConfigurationException(string.Join(Environment.NewLine, messages));
    }

    /// <summary>Throws <see cref="AutoMapperConfigurationException"/> when any errors or warnings are present.</summary>
    public void ThrowIfWarningsOrErrors()
    {
        if (Errors.Count == 0 && Warnings.Count == 0)
            return;

        var messages = new List<string>(Errors.Count + Warnings.Count);
        foreach (var error in Errors)
            messages.Add($"[Error:{error.Code}] {error.Message}");
        foreach (var warning in Warnings)
            messages.Add($"[Warning:{warning.Code}] {warning.Message}");

        throw new AutoMapperConfigurationException(string.Join(Environment.NewLine, messages));
    }

    /// <inheritdoc />
    public override string ToString()
    {
        if (Diagnostics.Count == 0)
            return "No mapping diagnostics.";

        var lines = new string[Diagnostics.Count];
        for (var i = 0; i < Diagnostics.Count; i++)
        {
            var d = Diagnostics[i];
            lines[i] = $"[{d.Severity}:{d.Code}] {d.Message}";
        }
        return string.Join(Environment.NewLine, lines);
    }
}

internal static class ConfigurationDiagnostics
{
    public static List<MappingDiagnostic> CollectValidationErrors(MapperConfiguration configuration)
    {
        var errors = new List<MappingDiagnostic>();
        foreach (var (pair, plan) in configuration.Plans)
        {
            if (plan.HasTypeConverter)
                continue;

            var dstDetails = TypeDetails.Get(pair.Destination);

            if (!plan.HasCustomConstruction)
            {
                if (plan.ConstructorPlan is { } cp)
                {
                    if (!cp.IsSatisfied && !plan.DisableCtorValidation)
                    {
                        errors.Add(new MappingDiagnostic(
                            MappingDiagnosticCode.MissingConstructor,
                            MappingDiagnosticSeverity.Error,
                            pair.Source,
                            pair.Destination,
                            null,
                            cp.FailureReason ?? $"{pair}: constructor parameters could not be mapped."));
                    }
                }
                else if (!dstDetails.CanConstructWithParameterlessCtor)
                {
                    errors.Add(new MappingDiagnostic(
                        MappingDiagnosticCode.MissingConstructor,
                        MappingDiagnosticSeverity.Error,
                        pair.Source,
                        pair.Destination,
                        null,
                        $"{pair}: a concrete destination with a public parameterless constructor is required."));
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
                    {
                        errors.Add(new MappingDiagnostic(
                            MappingDiagnosticCode.UnmappedSourceMember,
                            MappingDiagnosticSeverity.Error,
                            pair.Source,
                            pair.Destination,
                            srcProp.Name,
                            $"{pair}: unmapped source member {srcProp.Name}; use ForSourceMember with DoNotValidate or map it."));
                    }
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
                    {
                        errors.Add(new MappingDiagnostic(
                            MappingDiagnosticCode.UnmappedDestinationMember,
                            MappingDiagnosticSeverity.Error,
                            pair.Source,
                            pair.Destination,
                            target.Name,
                            $"{pair}.{target.Name}: unmapped; use ForMember with MapFrom or Ignore."));
                    }
                }
                else if (!rule.IsIgnored && !rule.UsesRuntimeType &&
                    rule.ProducerKind is not (MemberProducerKind.ValueResolver or MemberProducerKind.MemberValueResolver or MemberProducerKind.ValueConverter) &&
                    !configuration.CanMap(rule.SourceType, target.PropertyType))
                {
                    errors.Add(new MappingDiagnostic(
                        MappingDiagnosticCode.IncompatibleMemberConversion,
                        MappingDiagnosticSeverity.Error,
                        pair.Source,
                        pair.Destination,
                        target.Name,
                        $"{pair}.{target.Name}: no conversion from {rule.SourceType.Name} to {target.PropertyType.Name}; configure a map or use MapFrom."));
                }
            }
        }

        return errors;
    }

    public static ConfigurationAnalysisReport Analyze(MapperConfiguration configuration)
    {
        var diagnostics = CollectValidationErrors(configuration);

        CollectMemberConversionDiagnostics(configuration, diagnostics);
        CollectUnguardedCycles(configuration, diagnostics);

        diagnostics.Sort(static (a, b) =>
        {
            var sev = b.Severity.CompareTo(a.Severity);
            if (sev != 0) return sev;
            var src = string.CompareOrdinal(a.SourceType.FullName ?? a.SourceType.Name, b.SourceType.FullName ?? b.SourceType.Name);
            if (src != 0) return src;
            var dst = string.CompareOrdinal(a.DestinationType.FullName ?? a.DestinationType.Name, b.DestinationType.FullName ?? b.DestinationType.Name);
            if (dst != 0) return dst;
            var code = a.Code.CompareTo(b.Code);
            if (code != 0) return code;
            return string.CompareOrdinal(a.MemberName, b.MemberName);
        });

        return new ConfigurationAnalysisReport(diagnostics);
    }

    private static void CollectMemberConversionDiagnostics(MapperConfiguration configuration, List<MappingDiagnostic> diagnostics)
    {
        foreach (var (pair, plan) in configuration.Plans)
        {
            if (plan.HasTypeConverter)
                continue;

            if (plan.ConstructorPlan is { IsSatisfied: true } cp)
            {
                foreach (var arg in cp.Arguments)
                {
                    if (arg.IsDefaultValue || arg.ContextualDelegate is not null)
                        continue;

                    AnalyzeTypePairConversion(
                        configuration,
                        pair,
                        arg.Parameter.Name,
                        arg.SourceType,
                        arg.Parameter.ParameterType,
                        hasNullSubstitute: false,
                        diagnostics);
                }
            }

            foreach (var binding in plan.Bindings)
            {
                if (binding.CoveredByConstructor)
                    continue;
                if (binding.Rule is not { IsIgnored: false, HasProducer: true } rule)
                    continue;
                if (rule.UsesRuntimeType ||
                    rule.ProducerKind is MemberProducerKind.ValueResolver or MemberProducerKind.MemberValueResolver or MemberProducerKind.ValueConverter)
                    continue;

                AnalyzeTypePairConversion(
                    configuration,
                    pair,
                    binding.Target.Name,
                    rule.SourceType,
                    binding.Target.PropertyType,
                    rule.HasNullSubstitute,
                    diagnostics);
            }

            foreach (var pathBinding in plan.PathBindings)
            {
                if (pathBinding.Rule.IsIgnored || !pathBinding.Rule.HasProducer || pathBinding.Path.Length == 0)
                    continue;
                if (pathBinding.Rule.UsesRuntimeType ||
                    pathBinding.Rule.ProducerKind is MemberProducerKind.ValueResolver or MemberProducerKind.MemberValueResolver or MemberProducerKind.ValueConverter)
                    continue;

                AnalyzeTypePairConversion(
                    configuration,
                    pair,
                    pathBinding.PathKey,
                    pathBinding.Rule.SourceType,
                    pathBinding.Path[^1].PropertyType,
                    pathBinding.Rule.HasNullSubstitute,
                    diagnostics);
            }
        }
    }

    private static void AnalyzeTypePairConversion(
        MapperConfiguration configuration,
        Pair ownerPair,
        string? memberName,
        Type srcType,
        Type dstType,
        bool hasNullSubstitute,
        List<MappingDiagnostic> diagnostics)
    {
        if (srcType == dstType)
            return;

        if (configuration.TryPlan(new Pair(srcType, dstType), out _) ||
            configuration.PolymorphicDispatch.ContainsKey(new Pair(srcType, dstType)))
            return;

        if (!configuration.CanMap(srcType, dstType))
            return;

        if (BuiltInConversions.IsNarrowingConversion(srcType, dstType))
        {
            diagnostics.Add(new MappingDiagnostic(
                MappingDiagnosticCode.NarrowingConversion,
                MappingDiagnosticSeverity.Warning,
                ownerPair.Source,
                ownerPair.Destination,
                memberName,
                $"{ownerPair}.{memberName}: narrowing conversion from {srcType.Name} to {dstType.Name} may truncate values."));
        }

        if (Nullable.GetUnderlyingType(srcType) is not null &&
            dstType.IsValueType &&
            Nullable.GetUnderlyingType(dstType) is null &&
            !hasNullSubstitute)
        {
            diagnostics.Add(new MappingDiagnostic(
                MappingDiagnosticCode.NullableToNonNullableValue,
                MappingDiagnosticSeverity.Info,
                ownerPair.Source,
                ownerPair.Destination,
                memberName,
                $"{ownerPair}.{memberName}: mapping nullable {srcType.Name} to non-nullable {dstType.Name} defaults to {dstType.Name} default when null; consider NullSubstitute."));
        }

        var srcCore = Nullable.GetUnderlyingType(srcType) ?? srcType;
        var dstCore = Nullable.GetUnderlyingType(dstType) ?? dstType;
        if (srcCore == typeof(string) &&
            dstCore != typeof(string) &&
            dstCore != typeof(object) &&
            (dstCore.IsEnum || BuiltInConversions.CanParseFromString(dstCore)))
        {
            diagnostics.Add(new MappingDiagnostic(
                MappingDiagnosticCode.RuntimeStringParsing,
                MappingDiagnosticSeverity.Info,
                ownerPair.Source,
                ownerPair.Destination,
                memberName,
                $"{ownerPair}.{memberName}: converting string to {dstType.Name} parses at runtime and throws on malformed input."));
        }
    }

    private static void CollectUnguardedCycles(MapperConfiguration configuration, List<MappingDiagnostic> diagnostics)
    {
        var unguarded = new Dictionary<Pair, MappingPlan>();
        foreach (var (pair, plan) in configuration.Plans)
        {
            if (!plan.PreserveReferences && plan.DepthLimit <= 0 && !plan.HasTypeConverter)
                unguarded[pair] = plan;
        }

        if (unguarded.Count == 0)
            return;

        var nodes = unguarded.Keys
            .OrderBy(static p => p.Source.FullName ?? p.Source.Name, StringComparer.Ordinal)
            .ThenBy(static p => p.Destination.FullName ?? p.Destination.Name, StringComparer.Ordinal)
            .ToArray();

        var adjacency = new Dictionary<Pair, HashSet<Pair>>(unguarded.Count);
        foreach (var pair in nodes)
        {
            var edges = new HashSet<Pair>();
            adjacency[pair] = edges;
            var plan = unguarded[pair];

            if (plan.ConstructorPlan is { IsSatisfied: true } cp)
            {
                foreach (var arg in cp.Arguments)
                {
                    if (!arg.IsDefaultValue)
                        AddDependencyEdges(configuration, unguarded, arg.SourceType, arg.Parameter.ParameterType, edges, depth: 0);
                }
            }

            foreach (var binding in plan.Bindings)
            {
                if (binding.CoveredByConstructor)
                    continue;
                if (binding.Rule is { IsIgnored: false, HasProducer: true } rule)
                    AddDependencyEdges(configuration, unguarded, rule.SourceType, binding.Target.PropertyType, edges, depth: 0);
            }

            foreach (var pathBinding in plan.PathBindings)
            {
                if (!pathBinding.Rule.IsIgnored && pathBinding.Rule.HasProducer && pathBinding.Path.Length > 0)
                    AddDependencyEdges(configuration, unguarded, pathBinding.Rule.SourceType, pathBinding.Path[^1].PropertyType, edges, depth: 0);
            }
        }

        // Tarjan strongly connected components over unguarded plans.
        var index = 0;
        var indices = new Dictionary<Pair, int>(nodes.Length);
        var lowlink = new Dictionary<Pair, int>(nodes.Length);
        var onStack = new HashSet<Pair>(nodes.Length);
        var stack = new Stack<Pair>(nodes.Length);

        void StrongConnect(Pair v)
        {
            indices[v] = index;
            lowlink[v] = index;
            index++;
            stack.Push(v);
            onStack.Add(v);

            foreach (var w in adjacency[v])
            {
                if (!indices.ContainsKey(w))
                {
                    StrongConnect(w);
                    lowlink[v] = Math.Min(lowlink[v], lowlink[w]);
                }
                else if (onStack.Contains(w))
                {
                    lowlink[v] = Math.Min(lowlink[v], indices[w]);
                }
            }

            if (lowlink[v] != indices[v])
                return;

            var scc = new List<Pair>();
            Pair popped;
            do
            {
                popped = stack.Pop();
                onStack.Remove(popped);
                scc.Add(popped);
            } while (!popped.Equals(v));

            if (scc.Count > 1 || adjacency[v].Contains(v))
            {
                scc.Sort(static (a, b) =>
                {
                    var sc = string.CompareOrdinal(a.Source.FullName ?? a.Source.Name, b.Source.FullName ?? b.Source.Name);
                    return sc != 0 ? sc : string.CompareOrdinal(a.Destination.FullName ?? a.Destination.Name, b.Destination.FullName ?? b.Destination.Name);
                });

                var anchor = scc[0];
                var participants = string.Join(" -> ", scc.Select(static p => p.ToString()));
                if (scc.Count == 1)
                    participants = $"{anchor} -> {anchor}";

                diagnostics.Add(new MappingDiagnostic(
                    MappingDiagnosticCode.UnguardedReferenceCycle,
                    MappingDiagnosticSeverity.Warning,
                    anchor.Source,
                    anchor.Destination,
                    null,
                    $"Unguarded reference cycle detected ({participants}); configure PreserveReferences() or MaxDepth(...)."));
            }
        }

        foreach (var node in nodes)
        {
            if (!indices.ContainsKey(node))
                StrongConnect(node);
        }
    }

    private static void AddDependencyEdges(
        MapperConfiguration configuration,
        Dictionary<Pair, MappingPlan> unguarded,
        Type srcType,
        Type dstType,
        HashSet<Pair> edges,
        int depth)
    {
        if (depth > 3)
            return;

        var direct = new Pair(srcType, dstType);
        if (unguarded.ContainsKey(direct))
            edges.Add(direct);

        if (configuration.PolymorphicDispatch.TryGetValue(direct, out var polyPlan) &&
            unguarded.ContainsKey(polyPlan.Pair))
        {
            edges.Add(polyPlan.Pair);
        }

        if (srcType != typeof(object) && dstType != typeof(object) &&
            (configuration.Plans.ContainsKey(direct) || configuration.PolymorphicDispatch.ContainsKey(direct)))
        {
            foreach (var candidate in unguarded.Keys)
            {
                if (!candidate.Equals(direct) &&
                    srcType.IsAssignableFrom(candidate.Source) &&
                    dstType.IsAssignableFrom(candidate.Destination))
                {
                    edges.Add(candidate);
                }
            }
        }

        var dstDetails = TypeDetails.Get(dstType);
        var srcDetails = TypeDetails.Get(srcType);

        if (dstDetails.CollectionKind == CollectionKind.Dictionary &&
            dstDetails.KeyType is { } dstKey &&
            dstDetails.ValueType is { } dstVal)
        {
            foreach (var iface in srcType.GetInterfaces().Prepend(srcType))
            {
                if (iface.IsGenericType)
                {
                    var def = iface.GetGenericTypeDefinition();
                    if (def == typeof(IDictionary<,>) || def == typeof(IReadOnlyDictionary<,>))
                    {
                        var args = iface.GetGenericArguments();
                        AddDependencyEdges(configuration, unguarded, args[0], dstKey, edges, depth + 1);
                        AddDependencyEdges(configuration, unguarded, args[1], dstVal, edges, depth + 1);
                        break;
                    }
                }
            }
            return;
        }

        if (dstDetails.ElementType is { } dstElem && srcDetails.EnumerableElementType is { } srcElem)
            AddDependencyEdges(configuration, unguarded, srcElem, dstElem, edges, depth + 1);
    }
}
