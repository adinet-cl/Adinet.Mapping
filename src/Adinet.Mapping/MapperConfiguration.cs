using System.Reflection;

namespace AutoMapper;

public class AutoMapperConfigurationException(string message) : Exception(message);
public class AutoMapperMappingException(string message, Exception? inner = null) : Exception(message, inner);

public interface IConfigurationProvider
{
    IMapper CreateMapper();
    void AssertConfigurationIsValid();
}

public sealed class MapperConfiguration : IConfigurationProvider
{
    internal readonly record struct Pair(Type Source, Type Destination)
    {
        public override string ToString() => $"{Source.Name} -> {Destination.Name}";
    }
    internal sealed record Binding(PropertyInfo Target, MemberRule? Rule, bool MayUsePlan)
    {
        public Type? CollectionElement { get; } = Rule?.Read is not null
            ? Mapper.CollectionElement(Target.PropertyType)
            : null;
    }
    internal sealed record MappingPlan(Binding[] Bindings, Action<object, object, ResolutionContext>[] AfterMapActions,
        int DepthLimit, Lazy<Action<object, object, Pair>>? CompiledAssignments);
    private readonly Dictionary<Pair, MappingPlan> plans = [];

    public MapperConfiguration(Action<IMapperConfigurationExpression> configure)
    {
        var builder = new ConfigurationBuilder();
        configure(builder);
        builder.ApplyMapRules();
        // Use the complete set so a map registered later can still take precedence.
        var mappedDestinations = builder.Definitions.Select(definition => definition.Destination).ToHashSet();
        foreach (var definition in builder.Definitions)
        {
            var pair = new Pair(definition.Source, definition.Destination);
            var bindings = PublicProperties(pair.Destination).Where(p => p.SetMethod?.IsPublic == true)
                .Select(target => new Binding(target, Resolve(definition, target),
                    mappedDestinations.Contains(target.PropertyType))).ToArray();
            if (!plans.TryAdd(pair, new(bindings, definition.AfterMapActions.ToArray(), definition.DepthLimit,
                CompiledConventionPlan.TryCreate(pair, bindings))))
                throw new AutoMapperConfigurationException($"Duplicate map: {pair}.");
        }
    }

    private static IEnumerable<PropertyInfo> PublicProperties(Type type) =>
        type.GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(p => p.GetIndexParameters().Length == 0);

    private static MemberRule? Resolve(MapDefinition definition, PropertyInfo target)
    {
        if (definition.Rules.TryGetValue(target.Name, out var rule)) return rule;
        var source = PublicProperties(definition.Source)
            .FirstOrDefault(p => p.Name == target.Name && p.GetMethod?.IsPublic == true);
        return source is null ? null : new(source.PropertyType, source.Name,
            (value, _, _, _) => source.GetValue(value), ConventionSource: source);
    }

    internal bool TryPlan(Pair pair, out MappingPlan plan) => plans.TryGetValue(pair, out plan!);
    public IMapper CreateMapper() => new Mapper(this);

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

    public void AssertConfigurationIsValid()
    {
        var problems = new List<string>();
        foreach (var (pair, plan) in plans)
        {
            if (pair.Destination.IsAbstract || (!pair.Destination.IsValueType && pair.Destination.GetConstructor(Type.EmptyTypes) is null))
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
        if (Mapper.CollectionElement(destination) is { } target && Mapper.EnumerableElement(source) is { } element)
            return CanMap(element, target);
        var valueType = Nullable.GetUnderlyingType(destination) ?? destination;
        return valueType.IsAssignableFrom(Nullable.GetUnderlyingType(source) ?? source);
    }
}
