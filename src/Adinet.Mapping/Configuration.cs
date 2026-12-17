using System.Linq.Expressions;
using System.Reflection;

namespace AutoMapper;

/// <summary>Configures profiles, maps, and assembly scanning for a <see cref="MapperConfiguration"/>.</summary>
public interface IMapperConfigurationExpression
{
    /// <summary>Creates a mapping configuration between <typeparamref name="TSource"/> and <typeparamref name="TDestination"/>.</summary>
    IMappingExpression<TSource, TDestination> CreateMap<TSource, TDestination>();

    /// <summary>Registers a <typeparamref name="TProfile"/> instance.</summary>
    void AddProfile<TProfile>() where TProfile : Profile, new();

    /// <summary>Registers an existing <see cref="Profile"/> instance.</summary>
    void AddProfile(Profile profile);

    /// <summary>Scans the given assemblies for concrete <see cref="Profile"/> types.</summary>
    void AddMaps(params Assembly[] assembliesToScan) =>
        throw new NotSupportedException("This configuration does not support assembly scanning.");
}

/// <summary>Untyped mapping configuration expression.</summary>
public interface IMappingExpression
{
    /// <summary>Limits recursive traversal depth for this map.</summary>
    IMappingExpression MaxDepth(int depth);
}

/// <summary>Typed mapping configuration expression for <typeparamref name="TSource"/> to <typeparamref name="TDestination"/>.</summary>
public interface IMappingExpression<TSource, TDestination>
{
    /// <summary>Configures a single destination member.</summary>
    IMappingExpression<TSource, TDestination> ForMember<TMember>(
        Expression<Func<TDestination, TMember>> destination,
        Action<IMemberConfigurationExpression<TSource, TDestination, TMember>> configure);

    /// <summary>Registers an action that runs after mapping the destination members.</summary>
    /// <remarks>
    /// The destination is passed by value, as in AutoMapper 14. For a struct,
    /// the action receives a copy; changes to its fields or properties do not
    /// change the returned struct. Use member mapping to set those values.
    /// </remarks>
    IMappingExpression<TSource, TDestination> AfterMap(Action<TSource, TDestination, ResolutionContext> action) =>
        throw new NotSupportedException("This mapping expression does not support AfterMap.");

    /// <summary>Limits recursive traversal depth for this map.</summary>
    IMappingExpression<TSource, TDestination> MaxDepth(int depth) =>
        throw new NotSupportedException("This mapping expression does not support MaxDepth.");
}

/// <summary>Contextual member configuration methods kept on a base interface to preserve overload resolution.</summary>
public interface IContextualMemberConfigurationExpression<TSource, TDestination, TMember>
{
    /// <summary>Maps the destination member using a contextual four-argument resolver.</summary>
    void MapFrom<TResult>(Func<TSource, TDestination, TMember, ResolutionContext, TResult> resolver) =>
        throw new NotSupportedException("This member configuration does not support contextual resolvers.");
}

// Keep the original overload on the more derived interface so legacy calls
// such as MapFrom<TResult>(null) still bind to the expression overload.
/// <summary>Configures how a destination member is mapped.</summary>
public interface IMemberConfigurationExpression<TSource, TDestination, TMember>
    : IContextualMemberConfigurationExpression<TSource, TDestination, TMember>
{
    /// <summary>Maps the destination member from a source expression.</summary>
    void MapFrom<TResult>(Expression<Func<TSource, TResult>> source);

    /// <summary>Ignores the destination member during mapping and validation.</summary>
    void Ignore();
}

/// <summary>Base class for grouping <see cref="CreateMap{TSource, TDestination}"/> configurations.</summary>
public abstract class Profile
{
    internal List<MapDefinition> Definitions { get; } = [];

    /// <summary>Creates a mapping configuration between <typeparamref name="TSource"/> and <typeparamref name="TDestination"/>.</summary>
    public IMappingExpression<TSource, TDestination> CreateMap<TSource, TDestination>()
    {
        var definition = new MapDefinition(typeof(TSource), typeof(TDestination));
        Definitions.Add(definition);
        return new MappingExpression<TSource, TDestination>(definition);
    }
}

internal sealed class ConfigurationBuilder : Profile, IMapperConfigurationExpression, Internal.IProfileExpressionInternal
{
    private readonly List<Action<TypeMap, IMappingExpression>> mapRules = [];

    public void AddProfile<TProfile>() where TProfile : Profile, new() => AddProfile(new TProfile());
    public void AddProfile(Profile profile) => Definitions.AddRange(profile.Definitions);

    public void AddMaps(params Assembly[] assembliesToScan)
    {
        foreach (var assembly in assembliesToScan.Distinct())
            foreach (var type in assembly.DefinedTypes.Where(t =>
                !t.IsAbstract && !t.ContainsGenericParameters && t.IsSubclassOf(typeof(Profile))))
                AddProfile((Profile)Activator.CreateInstance(type.AsType())!);
    }

    public void ForAllMaps(Action<TypeMap, IMappingExpression> configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        mapRules.Add(configuration);
    }

    internal void ApplyMapRules()
    {
        if (mapRules.Count == 0) return;
        for (var i = 0; i < Definitions.Count; i++)
        {
            // Global rules belong to this configuration, not to a shared profile.
            var definition = Definitions[i].CopyForConfiguration();
            var typeMap = new TypeMap(definition);
            foreach (var rule in mapRules) rule(typeMap, definition);
            Definitions[i] = definition;
        }
    }
}

internal delegate object? MemberReader(object source, object target, PropertyInfo property, ResolutionContext context);

internal sealed record MemberRule(
    Type SourceType,
    string Description,
    MemberReader? Read,
    bool UsesRuntimeType = false,
    PropertyInfo? ConventionSource = null,
    LambdaExpression? SourceExpression = null,
    Delegate? TypedContextualResolver = null);

internal sealed class MapDefinition(Type source, Type destination) : IMappingExpression
{
    public Type Source { get; } = source;
    public Type Destination { get; } = destination;
    public Dictionary<string, MemberRule> Rules { get; } = [];
    public List<Action<object, object, ResolutionContext>> AfterMapActions { get; } = [];
    public List<Delegate> TypedAfterMapActions { get; } = [];
    public int DepthLimit { get; private set; }

    internal MapDefinition CopyForConfiguration()
    {
        var copy = new MapDefinition(Source, Destination) { DepthLimit = DepthLimit };
        foreach (var (name, rule) in Rules) copy.Rules.Add(name, rule);
        copy.AfterMapActions.AddRange(AfterMapActions);
        copy.TypedAfterMapActions.AddRange(TypedAfterMapActions);
        return copy;
    }

    public IMappingExpression MaxDepth(int depth)
    {
        DepthLimit = depth;
        return this;
    }
}

/// <summary>Describes a configured source-to-destination mapping.</summary>
public sealed class TypeMap
{
    private readonly MapDefinition definition;

    internal TypeMap(MapDefinition definition) => this.definition = definition;

    /// <summary>Source CLR type.</summary>
    public Type SourceType => definition.Source;

    /// <summary>Destination CLR type.</summary>
    public Type DestinationType => definition.Destination;

    /// <summary>Configured recursion depth limit, or 0 when unrestricted.</summary>
    public int MaxDepth => definition.DepthLimit;
}

internal sealed class MappingExpression<TSource, TDestination>(MapDefinition definition) : IMappingExpression<TSource, TDestination>
{
    public IMappingExpression<TSource, TDestination> MaxDepth(int depth)
    {
        definition.MaxDepth(depth);
        return this;
    }

    public IMappingExpression<TSource, TDestination> AfterMap(Action<TSource, TDestination, ResolutionContext> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        definition.TypedAfterMapActions.Add(action);
        definition.AfterMapActions.Add((source, destination, context) =>
            action((TSource)source, (TDestination)destination, context));
        return this;
    }

    public IMappingExpression<TSource, TDestination> ForMember<TMember>(
        Expression<Func<TDestination, TMember>> destination,
        Action<IMemberConfigurationExpression<TSource, TDestination, TMember>> configure)
    {
        if (destination.Body is not MemberExpression { Member: PropertyInfo property } member ||
            member.Expression != destination.Parameters[0] || property.SetMethod?.IsPublic != true)
            throw new ArgumentException("Select a direct public writable destination property.", nameof(destination));
        configure(new MemberOptions<TSource, TDestination, TMember>(rule => definition.Rules[property.Name] = rule));
        return this;
    }
}

internal sealed class MemberOptions<TSource, TDestination, TMember>(Action<MemberRule> set)
    : IMemberConfigurationExpression<TSource, TDestination, TMember>
{
    public void Ignore() => set(new(typeof(void), "ignored", null));

    public void MapFrom<TResult>(Func<TSource, TDestination, TMember, ResolutionContext, TResult> resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        set(new(typeof(TResult), "contextual resolver", (source, target, property, context) =>
            resolver((TSource)source, (TDestination)target,
                property.GetMethod is null ? default! : (TMember)property.GetValue(target)!, context),
            UsesRuntimeType: typeof(TResult) == typeof(object),
            TypedContextualResolver: resolver));
    }

    public void MapFrom<TResult>(Expression<Func<TSource, TResult>> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var read = source.Compile();
        set(new(typeof(TResult), source.Body.ToString(), (value, _, _, _) =>
        {
            try { return read((TSource)value); }
            catch (NullReferenceException) { return default(TResult); }
        }, SourceExpression: source));
    }
}
