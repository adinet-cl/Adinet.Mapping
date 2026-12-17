using System.Linq.Expressions;
using System.Reflection;
using AutoMapper.Configuration;

namespace AutoMapper;

/// <summary>Configures maps and conventions inside a profile or root configuration.</summary>
public interface IProfileExpression
{
    /// <summary>Gets or sets whether null source collections map to null instead of empty collections.</summary>
    bool? AllowNullCollections { get; set; }

    /// <summary>Gets or sets whether null source properties propagate as null.</summary>
    bool? AllowNullDestinationValues { get; set; }

    /// <summary>Gets or sets a predicate filtering which properties participate in convention mapping.</summary>
    Func<PropertyInfo, bool>? ShouldMapProperty { get; set; }

    /// <summary>Creates a mapping configuration between <typeparamref name="TSource"/> and <typeparamref name="TDestination"/>.</summary>
    IMappingExpression<TSource, TDestination> CreateMap<TSource, TDestination>();

    /// <summary>Creates a mapping configuration specifying which <see cref="MemberList"/> to validate.</summary>
    IMappingExpression<TSource, TDestination> CreateMap<TSource, TDestination>(MemberList memberList);

    /// <summary>Creates a non-generic mapping configuration.</summary>
    IMappingExpression CreateMap(Type sourceType, Type destinationType);

    /// <summary>Creates a non-generic mapping configuration specifying which <see cref="MemberList"/> to validate.</summary>
    IMappingExpression CreateMap(Type sourceType, Type destinationType, MemberList memberList);

    /// <summary>Disables automatic constructor mapping for maps defined in this profile.</summary>
    void DisableConstructorMapping();

    /// <summary>Ignores destination properties whose names start with <paramref name="propertyNameStartingWith"/>.</summary>
    void AddGlobalIgnore(string propertyNameStartingWith);
}

/// <summary>Configures profiles, maps, and assembly scanning for a <see cref="MapperConfiguration"/>.</summary>
public interface IMapperConfigurationExpression
{
    /// <summary>Gets or sets whether null source collections map to null instead of empty collections.</summary>
    bool? AllowNullCollections
    {
        get => throw new NotSupportedException("AllowNullCollections is not supported.");
        set => throw new NotSupportedException("AllowNullCollections is not supported.");
    }

    /// <summary>Gets or sets whether null source properties propagate as null.</summary>
    bool? AllowNullDestinationValues
    {
        get => throw new NotSupportedException("AllowNullDestinationValues is not supported.");
        set => throw new NotSupportedException("AllowNullDestinationValues is not supported.");
    }

    /// <summary>Gets or sets a predicate filtering which properties participate in convention mapping.</summary>
    Func<PropertyInfo, bool>? ShouldMapProperty
    {
        get => throw new NotSupportedException("ShouldMapProperty is not supported.");
        set => throw new NotSupportedException("ShouldMapProperty is not supported.");
    }

    /// <summary>Creates a mapping configuration between <typeparamref name="TSource"/> and <typeparamref name="TDestination"/>.</summary>
    IMappingExpression<TSource, TDestination> CreateMap<TSource, TDestination>();

    /// <summary>Creates a mapping configuration specifying which <see cref="MemberList"/> to validate.</summary>
    IMappingExpression<TSource, TDestination> CreateMap<TSource, TDestination>(MemberList memberList) =>
        throw new NotSupportedException("This configuration does not support MemberList selection.");

    /// <summary>Creates a non-generic mapping configuration.</summary>
    IMappingExpression CreateMap(Type sourceType, Type destinationType) =>
        throw new NotSupportedException("This configuration does not support non-generic CreateMap.");

    /// <summary>Creates a non-generic mapping configuration specifying which <see cref="MemberList"/> to validate.</summary>
    IMappingExpression CreateMap(Type sourceType, Type destinationType, MemberList memberList) =>
        throw new NotSupportedException("This configuration does not support non-generic CreateMap.");

    /// <summary>Registers a <typeparamref name="TProfile"/> instance.</summary>
    void AddProfile<TProfile>() where TProfile : Profile, new();

    /// <summary>Registers an existing <see cref="Profile"/> instance.</summary>
    void AddProfile(Profile profile);

    /// <summary>Instantiates and registers a profile of the specified <paramref name="profileType"/>.</summary>
    void AddProfile(Type profileType) =>
        throw new NotSupportedException("This configuration does not support AddProfile(Type).");

    /// <summary>Registers multiple <see cref="Profile"/> instances.</summary>
    void AddProfiles(IEnumerable<Profile> profiles) =>
        throw new NotSupportedException("This configuration does not support AddProfiles.");

    /// <summary>Scans the given assemblies for concrete <see cref="Profile"/> types.</summary>
    void AddMaps(params Assembly[] assembliesToScan) =>
        throw new NotSupportedException("This configuration does not support assembly scanning.");

    /// <summary>Scans the given assemblies for concrete <see cref="Profile"/> types.</summary>
    void AddMaps(IEnumerable<Assembly> assembliesToScan) =>
        throw new NotSupportedException("This configuration does not support assembly scanning.");

    /// <summary>Scans the assemblies containing the given marker types for concrete <see cref="Profile"/> types.</summary>
    void AddMaps(params Type[] handlerAssemblyMarkerTypes) =>
        throw new NotSupportedException("This configuration does not support marker-type scanning.");

    /// <summary>Scans the assemblies containing the given marker types for concrete <see cref="Profile"/> types.</summary>
    void AddMaps(IEnumerable<Type> handlerAssemblyMarkerTypes) =>
        throw new NotSupportedException("This configuration does not support marker-type scanning.");

    /// <summary>Scans the named assemblies for concrete <see cref="Profile"/> types.</summary>
    void AddMaps(params string[] assemblyNamesToScan) =>
        throw new NotSupportedException("This configuration does not support assembly-name scanning.");

    /// <summary>Scans the named assemblies for concrete <see cref="Profile"/> types.</summary>
    void AddMaps(IEnumerable<string> assemblyNamesToScan) =>
        throw new NotSupportedException("This configuration does not support assembly-name scanning.");

    /// <summary>Creates and configures a named inline profile.</summary>
    void CreateProfile(string profileName, Action<IProfileExpression> config) =>
        throw new NotSupportedException("This configuration does not support CreateProfile.");

    /// <summary>Configures the default service factory used for resolvers, converters, and mapping actions.</summary>
    void ConstructServicesUsing(Func<Type, object> constructor) =>
        throw new NotSupportedException("This configuration does not support ConstructServicesUsing.");

    /// <summary>Disables automatic constructor mapping across profiles in this configuration.</summary>
    void DisableConstructorMapping() =>
        throw new NotSupportedException("This configuration does not support DisableConstructorMapping.");

    /// <summary>Ignores destination properties whose names start with <paramref name="propertyNameStartingWith"/>.</summary>
    void AddGlobalIgnore(string propertyNameStartingWith) =>
        throw new NotSupportedException("This configuration does not support AddGlobalIgnore.");
}

/// <summary>Untyped mapping configuration expression.</summary>
public interface IMappingExpression
{
    /// <summary>Limits recursive traversal depth for this map.</summary>
    IMappingExpression MaxDepth(int depth);

    /// <summary>Includes a derived source/destination pair for polymorphic dispatch and rule inheritance.</summary>
    IMappingExpression Include(Type derivedSourceType, Type derivedDestinationType) =>
        throw new NotSupportedException("This mapping expression does not support Include.");

    /// <summary>Inherits mapping rules from a base source/destination pair.</summary>
    IMappingExpression IncludeBase(Type sourceBaseType, Type destinationBaseType) =>
        throw new NotSupportedException("This mapping expression does not support IncludeBase.");

    /// <summary>Includes all registered derived source/destination pairs automatically.</summary>
    IMappingExpression IncludeAllDerived() =>
        throw new NotSupportedException("This mapping expression does not support IncludeAllDerived.");

    /// <summary>Preserves object identity across cyclic or shared object graphs during a single <c>Map</c> call.</summary>
    IMappingExpression PreserveReferences() =>
        throw new NotSupportedException("This mapping expression does not support PreserveReferences.");

    /// <summary>Creates and returns a reverse untyped mapping expression.</summary>
    IMappingExpression ReverseMap() =>
        throw new NotSupportedException("This mapping expression does not support ReverseMap.");

    /// <summary>Replaces member mapping with an <see cref="ITypeConverter{TSource, TDestination}"/> of the specified type.</summary>
    void ConvertUsing(Type typeConverterType) =>
        throw new NotSupportedException("This mapping expression does not support ConvertUsing.");
}

/// <summary>Typed mapping configuration expression for <typeparamref name="TSource"/> to <typeparamref name="TDestination"/>.</summary>
public interface IMappingExpression<TSource, TDestination>
{
    /// <summary>Configures a single destination member.</summary>
    IMappingExpression<TSource, TDestination> ForMember<TMember>(
        Expression<Func<TDestination, TMember>> destination,
        Action<IMemberConfigurationExpression<TSource, TDestination, TMember>> configure);

    /// <summary>Configures a destination member by property name.</summary>
    IMappingExpression<TSource, TDestination> ForMember(
        string name,
        Action<IMemberConfigurationExpression<TSource, TDestination, object>> memberOptions) =>
        throw new NotSupportedException("This mapping expression does not support string-named ForMember.");

    /// <summary>Applies a configuration callback to all writable destination members.</summary>
    void ForAllMembers(Action<IMemberConfigurationExpression<TSource, TDestination, object>> memberOptions) =>
        throw new NotSupportedException("This mapping expression does not support ForAllMembers.");

    /// <summary>Configures a nested destination path.</summary>
    IMappingExpression<TSource, TDestination> ForPath<TMember>(
        Expression<Func<TDestination, TMember>> destinationMember,
        Action<IPathConfigurationExpression<TSource, TDestination, TMember>> memberOptions) =>
        throw new NotSupportedException("This mapping expression does not support ForPath.");

    /// <summary>Configures source member validation options.</summary>
    IMappingExpression<TSource, TDestination> ForSourceMember(
        Expression<Func<TSource, object>> sourceMember,
        Action<ISourceMemberConfigurationExpression> memberOptions) =>
        throw new NotSupportedException("This mapping expression does not support ForSourceMember.");

    /// <summary>Configures source member validation options by member name.</summary>
    IMappingExpression<TSource, TDestination> ForSourceMember(
        string sourceMemberName,
        Action<ISourceMemberConfigurationExpression> memberOptions) =>
        throw new NotSupportedException("This mapping expression does not support ForSourceMember.");

    /// <summary>Creates and returns a reverse mapping expression from <typeparamref name="TDestination"/> to <typeparamref name="TSource"/>.</summary>
    IMappingExpression<TDestination, TSource> ReverseMap() =>
        throw new NotSupportedException("This mapping expression does not support ReverseMap.");

    /// <summary>Includes a derived source/destination pair for polymorphic dispatch and rule inheritance.</summary>
    IMappingExpression<TSource, TDestination> Include<TDerivedSource, TDerivedDestination>()
        where TDerivedSource : TSource
        where TDerivedDestination : TDestination =>
        throw new NotSupportedException("This mapping expression does not support Include.");

    /// <summary>Includes a derived source/destination pair for polymorphic dispatch and rule inheritance.</summary>
    IMappingExpression<TSource, TDestination> Include(Type derivedSourceType, Type derivedDestinationType) =>
        throw new NotSupportedException("This mapping expression does not support Include.");

    /// <summary>Inherits mapping rules from a base source/destination pair.</summary>
    IMappingExpression<TSource, TDestination> IncludeBase<TSourceBase, TDestinationBase>() =>
        throw new NotSupportedException("This mapping expression does not support IncludeBase.");

    /// <summary>Inherits mapping rules from a base source/destination pair.</summary>
    IMappingExpression<TSource, TDestination> IncludeBase(Type sourceBaseType, Type destinationBaseType) =>
        throw new NotSupportedException("This mapping expression does not support IncludeBase.");

    /// <summary>Includes all registered derived source/destination pairs automatically.</summary>
    IMappingExpression<TSource, TDestination> IncludeAllDerived() =>
        throw new NotSupportedException("This mapping expression does not support IncludeAllDerived.");

    /// <summary>Preserves object identity across cyclic or shared object graphs during a single <c>Map</c> call.</summary>
    IMappingExpression<TSource, TDestination> PreserveReferences() =>
        throw new NotSupportedException("This mapping expression does not support PreserveReferences.");

    /// <summary>Registers an action executed before mapping destination members.</summary>
    IMappingExpression<TSource, TDestination> BeforeMap(Action<TSource, TDestination> beforeFunction) =>
        throw new NotSupportedException("This mapping expression does not support BeforeMap.");

    /// <summary>Registers an action executed before mapping destination members with context.</summary>
    IMappingExpression<TSource, TDestination> BeforeMap(Action<TSource, TDestination, ResolutionContext> beforeFunction) =>
        throw new NotSupportedException("This mapping expression does not support BeforeMap.");

    /// <summary>Registers an <see cref="IMappingAction{TSource, TDestination}"/> executed before mapping.</summary>
    IMappingExpression<TSource, TDestination> BeforeMap<TMappingAction>()
        where TMappingAction : IMappingAction<TSource, TDestination> =>
        throw new NotSupportedException("This mapping expression does not support BeforeMap.");

    /// <summary>Registers an action executed after mapping destination members.</summary>
    IMappingExpression<TSource, TDestination> AfterMap(Action<TSource, TDestination> afterFunction) =>
        throw new NotSupportedException("This mapping expression does not support AfterMap.");

    /// <summary>Registers an action that runs after mapping the destination members.</summary>
    /// <remarks>
    /// The destination is passed by value, as in AutoMapper 14. For a struct,
    /// the action receives a copy; changes to its fields or properties do not
    /// change the returned struct. Use member mapping to set those values.
    /// </remarks>
    IMappingExpression<TSource, TDestination> AfterMap(Action<TSource, TDestination, ResolutionContext> action) =>
        throw new NotSupportedException("This mapping expression does not support AfterMap.");

    /// <summary>Registers an <see cref="IMappingAction{TSource, TDestination}"/> executed after mapping.</summary>
    IMappingExpression<TSource, TDestination> AfterMap<TMappingAction>()
        where TMappingAction : IMappingAction<TSource, TDestination> =>
        throw new NotSupportedException("This mapping expression does not support AfterMap.");

    /// <summary>Limits recursive traversal depth for this map.</summary>
    IMappingExpression<TSource, TDestination> MaxDepth(int depth) =>
        throw new NotSupportedException("This mapping expression does not support MaxDepth.");

    /// <summary>Specifies a custom expression for constructing the destination object.</summary>
    IMappingExpression<TSource, TDestination> ConstructUsing(Expression<Func<TSource, TDestination>> ctor) =>
        throw new NotSupportedException("This mapping expression does not support ConstructUsing.");

    /// <summary>Specifies a custom contextual factory for constructing the destination object.</summary>
    IMappingExpression<TSource, TDestination> ConstructUsing(Func<TSource, ResolutionContext, TDestination> ctor) =>
        throw new NotSupportedException("This mapping expression does not support ConstructUsing.");

    /// <summary>Configures a constructor parameter on the destination type.</summary>
    IMappingExpression<TSource, TDestination> ForCtorParam(
        string ctorParamName,
        Action<ICtorParamConfigurationExpression<TSource>> paramOptions) =>
        throw new NotSupportedException("This mapping expression does not support ForCtorParam.");

    /// <summary>Disables validation of constructor parameters on this map.</summary>
    IMappingExpression<TSource, TDestination> DisableCtorValidation() =>
        throw new NotSupportedException("This mapping expression does not support DisableCtorValidation.");

    /// <summary>Ignores destination properties whose setters are not public.</summary>
    IMappingExpression<TSource, TDestination> IgnoreAllPropertiesWithAnInaccessibleSetter() =>
        throw new NotSupportedException("This mapping expression does not support IgnoreAllPropertiesWithAnInaccessibleSetter.");

    /// <summary>Replaces member mapping with a custom conversion delegate.</summary>
    void ConvertUsing(Func<TSource, TDestination, TDestination> mappingFunction) =>
        throw new NotSupportedException("This mapping expression does not support ConvertUsing.");

    /// <summary>Replaces member mapping with a custom contextual conversion delegate.</summary>
    void ConvertUsing(Func<TSource, TDestination, ResolutionContext, TDestination> mappingFunction) =>
        throw new NotSupportedException("This mapping expression does not support ConvertUsing.");

    /// <summary>Replaces member mapping with an <see cref="ITypeConverter{TSource, TDestination}"/> instance.</summary>
    void ConvertUsing(ITypeConverter<TSource, TDestination> converter) =>
        throw new NotSupportedException("This mapping expression does not support ConvertUsing.");

    /// <summary>Replaces member mapping with an <see cref="ITypeConverter{TSource, TDestination}"/> resolved via service construction.</summary>
    void ConvertUsing<TTypeConverter>() where TTypeConverter : ITypeConverter<TSource, TDestination> =>
        throw new NotSupportedException("This mapping expression does not support ConvertUsing.");

    /// <summary>Replaces member mapping with an <see cref="ITypeConverter{TSource, TDestination}"/> of the given type.</summary>
    void ConvertUsing(Type typeConverterType) =>
        throw new NotSupportedException("This mapping expression does not support ConvertUsing.");
}

/// <summary>Contextual member configuration methods kept on a base interface to preserve overload resolution.</summary>
public interface IContextualMemberConfigurationExpression<TSource, TDestination, TMember>
{
    /// <summary>Maps the destination member using a contextual four-argument resolver.</summary>
    void MapFrom<TResult>(Func<TSource, TDestination, TMember, ResolutionContext, TResult> resolver) =>
        throw new NotSupportedException("This member configuration does not support contextual resolvers.");

    /// <summary>Maps the destination member using a two-argument resolver.</summary>
    void MapFrom<TResult>(Func<TSource, TDestination, TResult> resolver) =>
        throw new NotSupportedException("This member configuration does not support resolvers.");

    /// <summary>Maps the destination member using a three-argument resolver.</summary>
    void MapFrom<TResult>(Func<TSource, TDestination, TMember, TResult> resolver) =>
        throw new NotSupportedException("This member configuration does not support resolvers.");

    /// <summary>Maps the destination member from a named source property or dotted path.</summary>
    void MapFrom(string sourceMembersPath) =>
        throw new NotSupportedException("This member configuration does not support path-based MapFrom.");

    /// <summary>Maps the destination member using an <see cref="IValueResolver{TSource, TDestination, TDestMember}"/> instance.</summary>
    void MapFrom(IValueResolver<TSource, TDestination, TMember> valueResolver) =>
        throw new NotSupportedException("This member configuration does not support IValueResolver.");

    /// <summary>Maps the destination member using an <see cref="IValueResolver{TSource, TDestination, TDestMember}"/> type.</summary>
    void MapFrom<TValueResolver>() where TValueResolver : IValueResolver<TSource, TDestination, TMember> =>
        throw new NotSupportedException("This member configuration does not support IValueResolver.");

    /// <summary>Maps the destination member using an <see cref="IMemberValueResolver{TSource, TDestination, TSourceMember, TDestMember}"/> instance.</summary>
    void MapFrom<TSourceMember>(
        IMemberValueResolver<TSource, TDestination, TSourceMember, TMember> valueResolver,
        Expression<Func<TSource, TSourceMember>> sourceMember) =>
        throw new NotSupportedException("This member configuration does not support IMemberValueResolver.");

    /// <summary>Maps the destination member using an <see cref="IMemberValueResolver{TSource, TDestination, TSourceMember, TDestMember}"/> type.</summary>
    void MapFrom<TValueResolver, TSourceMember>(Expression<Func<TSource, TSourceMember>> sourceMember)
        where TValueResolver : IMemberValueResolver<TSource, TDestination, TSourceMember, TMember> =>
        throw new NotSupportedException("This member configuration does not support IMemberValueResolver.");

    /// <summary>Maps the destination member using an <see cref="IMemberValueResolver{TSource, TDestination, TSourceMember, TDestMember}"/> type and source member name.</summary>
    void MapFrom<TValueResolver, TSourceMember>(string sourceMemberName)
        where TValueResolver : IMemberValueResolver<TSource, TDestination, TSourceMember, TMember> =>
        throw new NotSupportedException("This member configuration does not support IMemberValueResolver.");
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

    /// <summary>Gets the destination member metadata.</summary>
    MemberInfo DestinationMember =>
        throw new NotSupportedException("DestinationMember is not supported.");

    /// <summary>Substitutes <paramref name="nullSubstitute"/> when the resolved source value is null.</summary>
    void NullSubstitute(object? nullSubstitute) =>
        throw new NotSupportedException("NullSubstitute is not supported.");

    /// <summary>Sets explicit ordering for assigning this member.</summary>
    void SetMappingOrder(int mappingOrder) =>
        throw new NotSupportedException("SetMappingOrder is not supported.");

    /// <summary>Applies a post-resolution condition predicate.</summary>
    void Condition(Func<TSource, TDestination, TMember, TMember, ResolutionContext, bool> condition) =>
        throw new NotSupportedException("Condition is not supported.");

    /// <summary>Applies a post-resolution condition predicate.</summary>
    void Condition(Func<TSource, TDestination, TMember, TMember, bool> condition) =>
        throw new NotSupportedException("Condition is not supported.");

    /// <summary>Applies a post-resolution condition predicate.</summary>
    void Condition(Func<TSource, TDestination, TMember, bool> condition) =>
        throw new NotSupportedException("Condition is not supported.");

    /// <summary>Applies a post-resolution condition predicate.</summary>
    void Condition(Func<TSource, TDestination, bool> condition) =>
        throw new NotSupportedException("Condition is not supported.");

    /// <summary>Applies a post-resolution condition predicate.</summary>
    void Condition(Func<TSource, bool> condition) =>
        throw new NotSupportedException("Condition is not supported.");

    /// <summary>Applies a pre-condition evaluated before resolving the source member.</summary>
    void PreCondition(Func<TSource, TDestination, ResolutionContext, bool> condition) =>
        throw new NotSupportedException("PreCondition is not supported.");

    /// <summary>Applies a pre-condition evaluated before resolving the source member.</summary>
    void PreCondition(Func<TSource, ResolutionContext, bool> condition) =>
        throw new NotSupportedException("PreCondition is not supported.");

    /// <summary>Applies a pre-condition evaluated before resolving the source member.</summary>
    void PreCondition(Func<TSource, bool> condition) =>
        throw new NotSupportedException("PreCondition is not supported.");

    /// <summary>Applies a pre-condition evaluated before resolving the source member.</summary>
    void PreCondition(Func<ResolutionContext, bool> condition) =>
        throw new NotSupportedException("PreCondition is not supported.");

    /// <summary>Converts the convention-matched source member using <typeparamref name="TValueConverter"/>.</summary>
    void ConvertUsing<TValueConverter, TSourceMember>()
        where TValueConverter : IValueConverter<TSourceMember, TMember> =>
        throw new NotSupportedException("ConvertUsing is not supported.");

    /// <summary>Converts the selected source expression using <typeparamref name="TValueConverter"/>.</summary>
    void ConvertUsing<TValueConverter, TSourceMember>(Expression<Func<TSource, TSourceMember>> sourceMember)
        where TValueConverter : IValueConverter<TSourceMember, TMember> =>
        throw new NotSupportedException("ConvertUsing is not supported.");

    /// <summary>Converts the named source member using <typeparamref name="TValueConverter"/>.</summary>
    void ConvertUsing<TValueConverter, TSourceMember>(string sourceMemberName)
        where TValueConverter : IValueConverter<TSourceMember, TMember> =>
        throw new NotSupportedException("ConvertUsing is not supported.");

    /// <summary>Converts the convention-matched source member using <paramref name="valueConverter"/>.</summary>
    void ConvertUsing<TSourceMember>(IValueConverter<TSourceMember, TMember> valueConverter) =>
        throw new NotSupportedException("ConvertUsing is not supported.");

    /// <summary>Converts the selected source expression using <paramref name="valueConverter"/>.</summary>
    void ConvertUsing<TSourceMember>(
        IValueConverter<TSourceMember, TMember> valueConverter,
        Expression<Func<TSource, TSourceMember>> sourceMember) =>
        throw new NotSupportedException("ConvertUsing is not supported.");

    /// <summary>Converts the named source member using <paramref name="valueConverter"/>.</summary>
    void ConvertUsing<TSourceMember>(
        IValueConverter<TSourceMember, TMember> valueConverter,
        string sourceMemberName) =>
        throw new NotSupportedException("ConvertUsing is not supported.");

    /// <summary>Allows a null source collection to map to null for this member.</summary>
    void AllowNull() =>
        throw new NotSupportedException("AllowNull is not supported.");

    /// <summary>Maps a null source collection to an empty collection for this member.</summary>
    void DoNotAllowNull() =>
        throw new NotSupportedException("DoNotAllowNull is not supported.");

    /// <summary>Uses the existing destination member instance when available.</summary>
    void UseDestinationValue() =>
        throw new NotSupportedException("UseDestinationValue is not supported.");

    /// <summary>Creates a fresh destination member value instead of reusing the existing one.</summary>
    void DoNotUseDestinationValue() =>
        throw new NotSupportedException("DoNotUseDestinationValue is not supported.");
}

/// <summary>Base class for grouping <see cref="CreateMap{TSource, TDestination}()"/> configurations.</summary>
public abstract class Profile : IProfileExpression
{
    internal List<MapDefinition> Definitions { get; } = [];
    internal List<string> GlobalIgnores { get; } = [];
    internal bool ConstructorMappingDisabled { get; private set; }

    /// <summary>Gets or sets whether null source collections map to null instead of empty collections.</summary>
    public bool? AllowNullCollections { get; set; }

    /// <summary>Gets or sets whether null source properties propagate as null.</summary>
    public bool? AllowNullDestinationValues { get; set; }

    /// <summary>Gets or sets a predicate filtering which properties participate in convention mapping.</summary>
    public Func<PropertyInfo, bool>? ShouldMapProperty { get; set; }

    /// <summary>Disables automatic constructor mapping for maps defined in this profile.</summary>
    public void DisableConstructorMapping() => ConstructorMappingDisabled = true;

    /// <summary>Ignores destination properties whose names start with <paramref name="propertyNameStartingWith"/>.</summary>
    public void AddGlobalIgnore(string propertyNameStartingWith)
    {
        ArgumentNullException.ThrowIfNull(propertyNameStartingWith);
        GlobalIgnores.Add(propertyNameStartingWith);
    }

    /// <summary>Creates a mapping configuration between <typeparamref name="TSource"/> and <typeparamref name="TDestination"/>.</summary>
    public IMappingExpression<TSource, TDestination> CreateMap<TSource, TDestination>() =>
        CreateMap<TSource, TDestination>(MemberList.Destination);

    /// <summary>Creates a mapping configuration specifying which <see cref="MemberList"/> to validate.</summary>
    public IMappingExpression<TSource, TDestination> CreateMap<TSource, TDestination>(MemberList memberList)
    {
        var definition = new MapDefinition(typeof(TSource), typeof(TDestination), memberList, this);
        Definitions.Add(definition);
        return new MappingExpression<TSource, TDestination>(definition, this);
    }

    /// <summary>Creates a non-generic mapping configuration.</summary>
    public IMappingExpression CreateMap(Type sourceType, Type destinationType) =>
        CreateMap(sourceType, destinationType, MemberList.Destination);

    /// <summary>Creates a non-generic mapping configuration specifying which <see cref="MemberList"/> to validate.</summary>
    public IMappingExpression CreateMap(Type sourceType, Type destinationType, MemberList memberList)
    {
        ArgumentNullException.ThrowIfNull(sourceType);
        ArgumentNullException.ThrowIfNull(destinationType);
        var definition = new MapDefinition(sourceType, destinationType, memberList, this);
        Definitions.Add(definition);
        return new UntypedMappingExpression(definition, this);
    }
}

internal sealed class NamedProfile : Profile
{
    public NamedProfile(Action<IProfileExpression> configure) => configure(this);
}

/// <summary>Root configuration expression passed to <see cref="MapperConfiguration"/>.</summary>
public class MapperConfigurationExpression : Profile, IMapperConfigurationExpression, Internal.IProfileExpressionInternal
{
    private readonly List<Action<TypeMap, IMappingExpression>> mapRules = [];
    private readonly HashSet<Type> registeredProfileTypes = [];
    internal Func<Type, object>? ServiceCtor { get; private set; }

    /// <inheritdoc />
    public void AddProfile<TProfile>() where TProfile : Profile, new() => AddProfile(new TProfile());

    /// <inheritdoc />
    public void AddProfile(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        registeredProfileTypes.Add(profile.GetType());
        Definitions.AddRange(profile.Definitions);
        GlobalIgnores.AddRange(profile.GlobalIgnores);
    }

    /// <inheritdoc />
    public void AddProfile(Type profileType)
    {
        ArgumentNullException.ThrowIfNull(profileType);
        if (!profileType.IsSubclassOf(typeof(Profile)) || profileType.IsAbstract)
            throw new ArgumentException($"{profileType.Name} must be a concrete Profile subclass.", nameof(profileType));
        AddProfile((Profile)Activator.CreateInstance(profileType)!);
    }

    /// <inheritdoc />
    public void AddProfiles(IEnumerable<Profile> profiles)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        foreach (var profile in profiles)
            AddProfile(profile);
    }

    /// <inheritdoc />
    public void AddMaps(params Assembly[] assembliesToScan) => AddMaps((IEnumerable<Assembly>)assembliesToScan);

    /// <inheritdoc />
    public void AddMaps(IEnumerable<Assembly> assembliesToScan)
    {
        ArgumentNullException.ThrowIfNull(assembliesToScan);
        foreach (var assembly in assembliesToScan.Distinct())
            foreach (var type in assembly.DefinedTypes.Where(t =>
                !t.IsAbstract && !t.ContainsGenericParameters && t.IsSubclassOf(typeof(Profile))))
            {
                var profileType = type.AsType();
                if (!registeredProfileTypes.Contains(profileType))
                    AddProfile((Profile)Activator.CreateInstance(profileType)!);
            }
    }

    /// <inheritdoc />
    public void AddMaps(params Type[] handlerAssemblyMarkerTypes) =>
        AddMaps((IEnumerable<Type>)handlerAssemblyMarkerTypes);

    /// <inheritdoc />
    public void AddMaps(IEnumerable<Type> handlerAssemblyMarkerTypes)
    {
        ArgumentNullException.ThrowIfNull(handlerAssemblyMarkerTypes);
        AddMaps(handlerAssemblyMarkerTypes.Select(t => t.Assembly));
    }

    /// <inheritdoc />
    public void AddMaps(params string[] assemblyNamesToScan) =>
        AddMaps((IEnumerable<string>)assemblyNamesToScan);

    /// <inheritdoc />
    public void AddMaps(IEnumerable<string> assemblyNamesToScan)
    {
        ArgumentNullException.ThrowIfNull(assemblyNamesToScan);
        AddMaps(assemblyNamesToScan.Select(name => Assembly.Load(name)));
    }

    /// <inheritdoc />
    public void CreateProfile(string profileName, Action<IProfileExpression> config)
    {
        ArgumentNullException.ThrowIfNull(config);
        AddProfile(new NamedProfile(config));
    }

    /// <inheritdoc />
    public void ConstructServicesUsing(Func<Type, object> constructor)
    {
        ArgumentNullException.ThrowIfNull(constructor);
        ServiceCtor = constructor;
    }

    /// <inheritdoc />
    public void ForAllMaps(Action<TypeMap, IMappingExpression> configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        mapRules.Add(configuration);
    }

    internal bool EffectiveAllowNullCollections(MapDefinition def) =>
        def.OwnerProfile.AllowNullCollections ?? AllowNullCollections ?? false;

    internal bool EffectiveAllowNullDestinationValues(MapDefinition def) =>
        def.OwnerProfile.AllowNullDestinationValues ?? AllowNullDestinationValues ?? true;

    internal bool EffectiveDisableConstructorMapping(MapDefinition def) =>
        def.OwnerProfile.ConstructorMappingDisabled || ConstructorMappingDisabled;

    internal Func<PropertyInfo, bool>? EffectiveShouldMapProperty(MapDefinition def) =>
        def.OwnerProfile.ShouldMapProperty ?? ShouldMapProperty;

    internal IReadOnlyList<string> EffectiveGlobalIgnores(MapDefinition def) =>
        GlobalIgnores.Count > 0 ? GlobalIgnores : def.OwnerProfile.GlobalIgnores;

    internal void PrepareDefinitions()
    {
        var copies = new Dictionary<MapDefinition, MapDefinition>(ReferenceEqualityComparer.Instance);
        for (var i = 0; i < Definitions.Count; i++)
        {
            var original = Definitions[i];
            if (!ReferenceEquals(original.OwnerProfile, this))
            {
                var copy = original.CopyForConfiguration();
                copies[original] = copy;
                Definitions[i] = copy;
            }
        }

        for (var i = 0; i < Definitions.Count; i++)
        {
            var def = Definitions[i];
            if (def.ReverseSourceDefinition is { } srcDef)
            {
                if (copies.TryGetValue(srcDef, out var copiedSrc))
                    srcDef = copiedSrc;
                ApplyDerivedReverseRules(srcDef, def);
            }
        }

        ApplyTypeInheritance();

        for (var i = 0; i < Definitions.Count; i++)
        {
            var def = Definitions[i];
            def.ApplyDeferredForAllMembers();
            if (mapRules.Count > 0)
            {
                var typeMap = new TypeMap(def);
                foreach (var rule in mapRules) rule(typeMap, def);
            }
        }
    }

    private void ApplyTypeInheritance()
    {
        var byPair = new Dictionary<(Type Source, Type Destination), MapDefinition>(Definitions.Count);
        foreach (var def in Definitions)
            byPair.TryAdd((def.Source, def.Destination), def);

        // Expand IncludeAllDerived and synchronize Include <-> IncludeBase links.
        foreach (var def in Definitions)
        {
            if (def.IncludeAllDerivedFlag)
            {
                foreach (var candidate in Definitions)
                {
                    if (ReferenceEquals(candidate, def)) continue;
                    if (def.Source.IsAssignableFrom(candidate.Source) &&
                        def.Destination.IsAssignableFrom(candidate.Destination))
                    {
                        def.IncludedDerivedPairs.Add((candidate.Source, candidate.Destination));
                    }
                }
            }

            foreach (var derivedPair in def.IncludedDerivedPairs)
            {
                if (byPair.TryGetValue(derivedPair, out var derivedDef))
                    derivedDef.IncludedBasePairs.Add((def.Source, def.Destination));
            }
        }

        foreach (var def in Definitions)
        {
            foreach (var basePair in def.IncludedBasePairs)
            {
                if (byPair.TryGetValue(basePair, out var baseDef))
                    baseDef.IncludedDerivedPairs.Add((def.Source, def.Destination));
            }
        }

        // Topologically inherit rules from base definitions to derived definitions.
        var applied = new HashSet<MapDefinition>(ReferenceEqualityComparer.Instance);
        var visiting = new HashSet<MapDefinition>(ReferenceEqualityComparer.Instance);

        void ApplyBaseToDerived(MapDefinition derived)
        {
            if (!applied.Add(derived)) return;
            if (!visiting.Add(derived)) return;

            foreach (var basePair in derived.IncludedBasePairs)
            {
                if (!byPair.TryGetValue(basePair, out var baseDef)) continue;
                ApplyBaseToDerived(baseDef);
                InheritFromBase(baseDef, derived);
            }

            visiting.Remove(derived);
        }

        foreach (var def in Definitions)
            ApplyBaseToDerived(def);
    }

    private static void InheritFromBase(MapDefinition baseDef, MapDefinition derivedDef)
    {
        foreach (var (name, baseRule) in baseDef.Rules)
        {
            if (!derivedDef.Rules.TryGetValue(name, out var derivedRule))
            {
                derivedDef.Rules[name] = baseRule.Clone();
            }
            else if (!derivedRule.HasProducer && !derivedRule.IsIgnored)
            {
                var merged = baseRule.Clone();
                merged.CopyModifiersFrom(derivedRule);
                derivedDef.Rules[name] = merged;
            }
        }

        foreach (var pathRule in baseDef.PathRules)
        {
            if (!derivedDef.PathRules.Any(p => p.PathKey == pathRule.PathKey))
                derivedDef.PathRules.Add(pathRule);
        }

        if (baseDef.BeforeMapActions.Count > 0)
        {
            derivedDef.BeforeMapActions.InsertRange(0, baseDef.BeforeMapActions);
            derivedDef.TypedBeforeMapActions.InsertRange(0, baseDef.TypedBeforeMapActions);
        }
        if (baseDef.BeforeMapServiceTypes.Count > 0)
            derivedDef.BeforeMapServiceTypes.InsertRange(0, baseDef.BeforeMapServiceTypes);

        if (baseDef.AfterMapActions.Count > 0)
        {
            derivedDef.AfterMapActions.InsertRange(0, baseDef.AfterMapActions);
            derivedDef.TypedAfterMapActions.InsertRange(0, baseDef.TypedAfterMapActions);
        }
        if (baseDef.AfterMapServiceTypes.Count > 0)
            derivedDef.AfterMapServiceTypes.InsertRange(0, baseDef.AfterMapServiceTypes);

        if (derivedDef.DepthLimit == 0 && baseDef.DepthLimit > 0)
            derivedDef.MaxDepth(baseDef.DepthLimit);

        if (baseDef.PreserveReferencesFlag)
            derivedDef.PreserveReferencesFlag = true;
    }

    private static void ApplyDerivedReverseRules(MapDefinition forward, MapDefinition reverse)
    {
        var dstDetails = TypeDetails.Get(forward.Destination);
        var srcDetails = TypeDetails.Get(forward.Source);

        foreach (var (dstName, rule) in forward.Rules)
        {
            if (rule.ProducerKind == MemberProducerKind.Ignored)
                continue;

            if (!dstDetails.ReadablePropertyMap.TryGetValue(dstName, out var dstProp))
                continue;

            if (rule.SourceExpression is { } expr &&
                TryExtractMemberChain(expr.Body, expr.Parameters[0], out var chain) &&
                chain.Length > 0)
            {
                if (chain.Length == 1 && chain[0] is PropertyInfo singleProp && singleProp.SetMethod?.IsPublic == true)
                {
                    if (!reverse.Rules.ContainsKey(singleProp.Name))
                    {
                        var revParam = Expression.Parameter(reverse.Source, "s");
                        var revLambda = Expression.Lambda(Expression.Property(revParam, dstProp), revParam);
                        reverse.Rules[singleProp.Name] = new MemberRule
                        {
                            ProducerKind = MemberProducerKind.Expression,
                            SourceType = dstProp.PropertyType,
                            Description = dstProp.Name,
                            SourceExpression = revLambda,
                            Read = (value, _, _, _) => dstProp.GetValue(value)
                        };
                    }
                }
                else if (chain.All(m => m is PropertyInfo p && p.SetMethod?.IsPublic == true && p.GetMethod?.IsPublic == true))
                {
                    var propChain = chain.Cast<PropertyInfo>().ToArray();
                    var pathKey = string.Join('.', propChain.Select(p => p.Name));
                    if (!reverse.PathRules.Any(pr => pr.PathKey == pathKey))
                    {
                        var revParam = Expression.Parameter(reverse.Source, "s");
                        var revLambda = Expression.Lambda(Expression.Property(revParam, dstProp), revParam);
                        reverse.PathRules.Add(new PathRule(propChain, pathKey, new MemberRule
                        {
                            ProducerKind = MemberProducerKind.Expression,
                            SourceType = dstProp.PropertyType,
                            Description = dstProp.Name,
                            SourceExpression = revLambda,
                            Read = (value, _, _, _) => dstProp.GetValue(value)
                        }));
                    }
                }
            }
        }

        foreach (var dstProp in dstDetails.ReadableProperties)
        {
            if (forward.Rules.ContainsKey(dstProp.Name))
                continue;
            if (srcDetails.ReadablePropertyMap.ContainsKey(dstProp.Name))
                continue;

            var flattened = FlatteningResolver.TryResolve(forward.Source, dstProp.Name);
            if (flattened is { Chain.Length: >= 2 } &&
                flattened.Chain.All(m => m is PropertyInfo p && p.SetMethod?.IsPublic == true && p.GetMethod?.IsPublic == true))
            {
                var propChain = flattened.Chain.Cast<PropertyInfo>().ToArray();
                var pathKey = string.Join('.', propChain.Select(p => p.Name));
                if (!reverse.PathRules.Any(pr => pr.PathKey == pathKey))
                {
                    var revParam = Expression.Parameter(reverse.Source, "s");
                    var revLambda = Expression.Lambda(Expression.Property(revParam, dstProp), revParam);
                    reverse.PathRules.Add(new PathRule(propChain, pathKey, new MemberRule
                    {
                        ProducerKind = MemberProducerKind.Expression,
                        SourceType = dstProp.PropertyType,
                        Description = dstProp.Name,
                        SourceExpression = revLambda,
                        Read = (value, _, _, _) => dstProp.GetValue(value)
                    }));
                }
            }
        }
    }

    internal static bool TryExtractMemberChain(Expression body, ParameterExpression rootParam, out MemberInfo[] chain)
    {
        var list = new List<MemberInfo>();
        var current = body;
        while (current is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unary)
            current = unary.Operand;

        while (current is MemberExpression { Member: PropertyInfo prop } me)
        {
            list.Add(prop);
            current = me.Expression!;
        }

        if (current == rootParam && list.Count > 0)
        {
            list.Reverse();
            chain = list.ToArray();
            return true;
        }

        chain = [];
        return false;
    }
}

internal enum MemberProducerKind
{
    None = 0,
    Convention = 1,
    Expression = 2,
    ContextualDelegate = 3,
    Ignored = 4,
    ValueResolver = 5,
    MemberValueResolver = 6,
    ValueConverter = 7
}

internal enum ConditionKind : byte
{
    Src = 1,
    SrcDst = 2,
    SrcDstMember = 3,
    SrcDstMemberDestMember = 4,
    SrcDstMemberDestMemberCtx = 5
}

internal enum PreConditionKind : byte
{
    Ctx = 1,
    Src = 2,
    SrcCtx = 3,
    SrcDstCtx = 4
}

internal sealed record ConditionSpec(Delegate Predicate, Type DeclaredMemberType, ConditionKind Kind);
internal sealed record PreConditionSpec(Delegate Predicate, PreConditionKind Kind);

internal delegate object? MemberReader(object source, object target, PropertyInfo property, ResolutionContext context);

internal sealed class MemberRule
{
    public MemberProducerKind ProducerKind { get; set; }
    public Type SourceType { get; set; } = typeof(void);
    public string Description { get; set; } = "";
    public MemberReader? Read { get; set; }
    public bool UsesRuntimeType { get; set; }
    public PropertyInfo? ConventionSource { get; set; }
    public LambdaExpression? SourceExpression { get; set; }
    public Delegate? TypedContextualResolver { get; set; }
    public byte ContextualResolverArity { get; set; }
    public MemberInfo[]? FlattenedChain { get; set; }

    public Type? ResolverOrConverterType { get; set; }
    public object? ResolverOrConverterInstance { get; set; }
    public string? SourceMemberName { get; set; }
    public Type? SourceMemberType { get; set; }

    public List<PreConditionSpec>? PreConditions { get; set; }
    public List<ConditionSpec>? Conditions { get; set; }
    public bool HasNullSubstitute { get; set; }
    public object? NullSubstituteValue { get; set; }
    public int? MappingOrder { get; set; }
    public bool? AllowNullCollection { get; set; }

    public bool IsIgnored => ProducerKind == MemberProducerKind.Ignored;
    public bool HasProducer => ProducerKind != MemberProducerKind.None;

    public MemberRule Clone() => new()
    {
        ProducerKind = ProducerKind,
        SourceType = SourceType,
        Description = Description,
        Read = Read,
        UsesRuntimeType = UsesRuntimeType,
        ConventionSource = ConventionSource,
        SourceExpression = SourceExpression,
        TypedContextualResolver = TypedContextualResolver,
        ContextualResolverArity = ContextualResolverArity,
        FlattenedChain = FlattenedChain,
        ResolverOrConverterType = ResolverOrConverterType,
        ResolverOrConverterInstance = ResolverOrConverterInstance,
        SourceMemberName = SourceMemberName,
        SourceMemberType = SourceMemberType,
        PreConditions = PreConditions is null ? null : [.. PreConditions],
        Conditions = Conditions is null ? null : [.. Conditions],
        HasNullSubstitute = HasNullSubstitute,
        NullSubstituteValue = NullSubstituteValue,
        MappingOrder = MappingOrder,
        AllowNullCollection = AllowNullCollection
    };

    public void CopyModifiersFrom(MemberRule source)
    {
        if (source.PreConditions is not null)
        {
            PreConditions ??= [];
            PreConditions.AddRange(source.PreConditions);
        }
        if (source.Conditions is not null)
        {
            Conditions ??= [];
            Conditions.AddRange(source.Conditions);
        }
        if (source.HasNullSubstitute)
        {
            HasNullSubstitute = true;
            NullSubstituteValue = source.NullSubstituteValue;
        }
        if (source.MappingOrder.HasValue)
            MappingOrder = source.MappingOrder;
        if (source.AllowNullCollection.HasValue)
            AllowNullCollection = source.AllowNullCollection;
    }
}

internal sealed record CtorParamRule(
    string ParamName,
    LambdaExpression? SourceExpression,
    Delegate? ContextualDelegate);

internal sealed record PathRule(
    PropertyInfo[] Path,
    string PathKey,
    MemberRule Rule,
    Delegate? PathCondition = null);

internal sealed class MapDefinition(Type source, Type destination, MemberList memberList, Profile ownerProfile) : IMappingExpression
{
    public MapDefinition(Type source, Type destination) : this(source, destination, MemberList.Destination, null!) { }

    public Type Source { get; } = source;
    public Type Destination { get; } = destination;
    public MemberList MemberList { get; } = memberList;
    public Profile OwnerProfile { get; } = ownerProfile;

    public Dictionary<string, MemberRule> Rules { get; } = [];
    public HashSet<string> IgnoredSourceMembers { get; } = new(StringComparer.Ordinal);
    public List<Action<MemberRule>> ForAllMemberCallbacks { get; } = [];
    public List<PathRule> PathRules { get; } = [];
    public Dictionary<string, CtorParamRule> CtorParamRules { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<(Type Source, Type Destination)> IncludedDerivedPairs { get; } = [];
    public HashSet<(Type Source, Type Destination)> IncludedBasePairs { get; } = [];
    public bool IncludeAllDerivedFlag { get; set; }
    public bool PreserveReferencesFlag { get; set; }

    public List<Action<object, object, ResolutionContext>> BeforeMapActions { get; } = [];
    public List<Delegate> TypedBeforeMapActions { get; } = [];
    public List<Type> BeforeMapServiceTypes { get; } = [];

    public List<Action<object, object, ResolutionContext>> AfterMapActions { get; } = [];
    public List<Delegate> TypedAfterMapActions { get; } = [];
    public List<Type> AfterMapServiceTypes { get; } = [];

    public LambdaExpression? ConstructUsingExpression { get; set; }
    public Delegate? ConstructUsingDelegate { get; set; }

    public Delegate? TypeConverterDelegate { get; set; }
    public byte TypeConverterArity { get; set; }
    public object? TypeConverterInstance { get; set; }
    public Type? TypeConverterType { get; set; }

    public bool DisableCtorValidationFlag { get; set; }
    public bool IgnoreInaccessibleSetters { get; set; }
    public int DepthLimit { get; private set; }
    public MapDefinition? ReverseSourceDefinition { get; set; }

    internal MapDefinition CopyForConfiguration()
    {
        var copy = new MapDefinition(Source, Destination, MemberList, OwnerProfile)
        {
            DepthLimit = DepthLimit,
            ConstructUsingExpression = ConstructUsingExpression,
            ConstructUsingDelegate = ConstructUsingDelegate,
            TypeConverterDelegate = TypeConverterDelegate,
            TypeConverterArity = TypeConverterArity,
            TypeConverterInstance = TypeConverterInstance,
            TypeConverterType = TypeConverterType,
            DisableCtorValidationFlag = DisableCtorValidationFlag,
            IgnoreInaccessibleSetters = IgnoreInaccessibleSetters,
            ReverseSourceDefinition = ReverseSourceDefinition,
            IncludeAllDerivedFlag = IncludeAllDerivedFlag,
            PreserveReferencesFlag = PreserveReferencesFlag
        };
        foreach (var (name, rule) in Rules) copy.Rules.Add(name, rule.Clone());
        foreach (var srcName in IgnoredSourceMembers) copy.IgnoredSourceMembers.Add(srcName);
        copy.ForAllMemberCallbacks.AddRange(ForAllMemberCallbacks);
        copy.PathRules.AddRange(PathRules);
        foreach (var (k, v) in CtorParamRules) copy.CtorParamRules.Add(k, v);
        foreach (var p in IncludedDerivedPairs) copy.IncludedDerivedPairs.Add(p);
        foreach (var p in IncludedBasePairs) copy.IncludedBasePairs.Add(p);
        copy.BeforeMapActions.AddRange(BeforeMapActions);
        copy.TypedBeforeMapActions.AddRange(TypedBeforeMapActions);
        copy.BeforeMapServiceTypes.AddRange(BeforeMapServiceTypes);
        copy.AfterMapActions.AddRange(AfterMapActions);
        copy.TypedAfterMapActions.AddRange(TypedAfterMapActions);
        copy.AfterMapServiceTypes.AddRange(AfterMapServiceTypes);
        return copy;
    }

    internal void ApplyDeferredForAllMembers()
    {
        if (ForAllMemberCallbacks.Count == 0) return;
        var dstDetails = TypeDetails.Get(Destination);
        foreach (var prop in dstDetails.WritableProperties)
        {
            var rule = Rules.TryGetValue(prop.Name, out var existing) ? existing : new MemberRule();
            foreach (var callback in ForAllMemberCallbacks)
                callback(rule);
            Rules[prop.Name] = rule;
        }
    }

    public IMappingExpression MaxDepth(int depth)
    {
        DepthLimit = depth;
        return this;
    }

    public IMappingExpression Include(Type derivedSourceType, Type derivedDestinationType)
    {
        IncludedDerivedPairs.Add((derivedSourceType, derivedDestinationType));
        return this;
    }

    public IMappingExpression IncludeBase(Type sourceBaseType, Type destinationBaseType)
    {
        IncludedBasePairs.Add((sourceBaseType, destinationBaseType));
        return this;
    }

    public IMappingExpression IncludeAllDerived()
    {
        IncludeAllDerivedFlag = true;
        return this;
    }

    public IMappingExpression PreserveReferences()
    {
        PreserveReferencesFlag = true;
        return this;
    }

    public IMappingExpression ReverseMap()
    {
        var reverseDef = new MapDefinition(Destination, Source, MemberList, OwnerProfile)
        {
            ReverseSourceDefinition = this
        };
        OwnerProfile.Definitions.Add(reverseDef);
        return reverseDef;
    }

    public void ConvertUsing(Type typeConverterType)
    {
        ArgumentNullException.ThrowIfNull(typeConverterType);
        TypeConverterType = typeConverterType;
        TypeConverterInstance = null;
        TypeConverterDelegate = null;
    }
}

internal sealed class UntypedMappingExpression(MapDefinition definition, Profile ownerProfile) : IMappingExpression
{
    public IMappingExpression MaxDepth(int depth)
    {
        definition.MaxDepth(depth);
        return this;
    }

    public IMappingExpression Include(Type derivedSourceType, Type derivedDestinationType)
    {
        ArgumentNullException.ThrowIfNull(derivedSourceType);
        ArgumentNullException.ThrowIfNull(derivedDestinationType);
        definition.Include(derivedSourceType, derivedDestinationType);
        return this;
    }

    public IMappingExpression IncludeBase(Type sourceBaseType, Type destinationBaseType)
    {
        ArgumentNullException.ThrowIfNull(sourceBaseType);
        ArgumentNullException.ThrowIfNull(destinationBaseType);
        definition.IncludeBase(sourceBaseType, destinationBaseType);
        return this;
    }

    public IMappingExpression IncludeAllDerived()
    {
        definition.IncludeAllDerived();
        return this;
    }

    public IMappingExpression PreserveReferences()
    {
        definition.PreserveReferences();
        return this;
    }

    public IMappingExpression ReverseMap()
    {
        var reverseDef = new MapDefinition(definition.Destination, definition.Source, definition.MemberList, ownerProfile)
        {
            ReverseSourceDefinition = definition
        };
        ownerProfile.Definitions.Add(reverseDef);
        return new UntypedMappingExpression(reverseDef, ownerProfile);
    }

    public void ConvertUsing(Type typeConverterType) => definition.ConvertUsing(typeConverterType);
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

internal sealed class MappingExpression<TSource, TDestination>(MapDefinition definition, Profile ownerProfile)
    : IMappingExpression<TSource, TDestination>
{
    public IMappingExpression<TSource, TDestination> MaxDepth(int depth)
    {
        definition.MaxDepth(depth);
        return this;
    }

    public IMappingExpression<TSource, TDestination> Include<TDerivedSource, TDerivedDestination>()
        where TDerivedSource : TSource
        where TDerivedDestination : TDestination =>
        Include(typeof(TDerivedSource), typeof(TDerivedDestination));

    public IMappingExpression<TSource, TDestination> Include(Type derivedSourceType, Type derivedDestinationType)
    {
        ArgumentNullException.ThrowIfNull(derivedSourceType);
        ArgumentNullException.ThrowIfNull(derivedDestinationType);
        definition.IncludedDerivedPairs.Add((derivedSourceType, derivedDestinationType));
        return this;
    }

    public IMappingExpression<TSource, TDestination> IncludeBase<TSourceBase, TDestinationBase>() =>
        IncludeBase(typeof(TSourceBase), typeof(TDestinationBase));

    public IMappingExpression<TSource, TDestination> IncludeBase(Type sourceBaseType, Type destinationBaseType)
    {
        ArgumentNullException.ThrowIfNull(sourceBaseType);
        ArgumentNullException.ThrowIfNull(destinationBaseType);
        definition.IncludedBasePairs.Add((sourceBaseType, destinationBaseType));
        return this;
    }

    public IMappingExpression<TSource, TDestination> IncludeAllDerived()
    {
        definition.IncludeAllDerivedFlag = true;
        return this;
    }

    public IMappingExpression<TSource, TDestination> PreserveReferences()
    {
        definition.PreserveReferencesFlag = true;
        return this;
    }

    public IMappingExpression<TSource, TDestination> BeforeMap(Action<TSource, TDestination> beforeFunction)
    {
        ArgumentNullException.ThrowIfNull(beforeFunction);
        Action<TSource, TDestination, ResolutionContext> wrapped = (s, d, _) => beforeFunction(s, d);
        definition.TypedBeforeMapActions.Add(wrapped);
        definition.BeforeMapActions.Add((source, destination, _) =>
            beforeFunction((TSource)source, (TDestination)destination));
        return this;
    }

    public IMappingExpression<TSource, TDestination> BeforeMap(Action<TSource, TDestination, ResolutionContext> beforeFunction)
    {
        ArgumentNullException.ThrowIfNull(beforeFunction);
        definition.TypedBeforeMapActions.Add(beforeFunction);
        definition.BeforeMapActions.Add((source, destination, context) =>
            beforeFunction((TSource)source, (TDestination)destination, context));
        return this;
    }

    public IMappingExpression<TSource, TDestination> BeforeMap<TMappingAction>()
        where TMappingAction : IMappingAction<TSource, TDestination>
    {
        definition.BeforeMapServiceTypes.Add(typeof(TMappingAction));
        return this;
    }

    public IMappingExpression<TSource, TDestination> AfterMap(Action<TSource, TDestination> afterFunction)
    {
        ArgumentNullException.ThrowIfNull(afterFunction);
        Action<TSource, TDestination, ResolutionContext> wrapped = (s, d, _) => afterFunction(s, d);
        definition.TypedAfterMapActions.Add(wrapped);
        definition.AfterMapActions.Add((source, destination, _) =>
            afterFunction((TSource)source, (TDestination)destination));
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

    public IMappingExpression<TSource, TDestination> AfterMap<TMappingAction>()
        where TMappingAction : IMappingAction<TSource, TDestination>
    {
        definition.AfterMapServiceTypes.Add(typeof(TMappingAction));
        return this;
    }

    public IMappingExpression<TSource, TDestination> ConstructUsing(Expression<Func<TSource, TDestination>> ctor)
    {
        ArgumentNullException.ThrowIfNull(ctor);
        definition.ConstructUsingExpression = ctor;
        definition.ConstructUsingDelegate = null;
        return this;
    }

    public IMappingExpression<TSource, TDestination> ConstructUsing(Func<TSource, ResolutionContext, TDestination> ctor)
    {
        ArgumentNullException.ThrowIfNull(ctor);
        definition.ConstructUsingDelegate = ctor;
        definition.ConstructUsingExpression = null;
        return this;
    }

    public IMappingExpression<TSource, TDestination> ForCtorParam(
        string ctorParamName,
        Action<ICtorParamConfigurationExpression<TSource>> paramOptions)
    {
        ArgumentNullException.ThrowIfNull(ctorParamName);
        ArgumentNullException.ThrowIfNull(paramOptions);
        var options = new CtorParamOptions<TSource>(ctorParamName);
        paramOptions(options);
        definition.CtorParamRules[ctorParamName] = options.Build();
        return this;
    }

    public IMappingExpression<TSource, TDestination> DisableCtorValidation()
    {
        definition.DisableCtorValidationFlag = true;
        return this;
    }

    public IMappingExpression<TSource, TDestination> IgnoreAllPropertiesWithAnInaccessibleSetter()
    {
        definition.IgnoreInaccessibleSetters = true;
        return this;
    }

    public void ConvertUsing(Func<TSource, TDestination, TDestination> mappingFunction)
    {
        ArgumentNullException.ThrowIfNull(mappingFunction);
        definition.TypeConverterDelegate = mappingFunction;
        definition.TypeConverterArity = 2;
        definition.TypeConverterInstance = null;
        definition.TypeConverterType = null;
    }

    public void ConvertUsing(Func<TSource, TDestination, ResolutionContext, TDestination> mappingFunction)
    {
        ArgumentNullException.ThrowIfNull(mappingFunction);
        definition.TypeConverterDelegate = mappingFunction;
        definition.TypeConverterArity = 3;
        definition.TypeConverterInstance = null;
        definition.TypeConverterType = null;
    }

    public void ConvertUsing(ITypeConverter<TSource, TDestination> converter)
    {
        ArgumentNullException.ThrowIfNull(converter);
        definition.TypeConverterInstance = converter;
        definition.TypeConverterType = null;
        definition.TypeConverterDelegate = null;
    }

    public void ConvertUsing<TTypeConverter>() where TTypeConverter : ITypeConverter<TSource, TDestination>
    {
        definition.TypeConverterType = typeof(TTypeConverter);
        definition.TypeConverterInstance = null;
        definition.TypeConverterDelegate = null;
    }

    public void ConvertUsing(Type typeConverterType) => definition.ConvertUsing(typeConverterType);

    public IMappingExpression<TDestination, TSource> ReverseMap()
    {
        var reverseDef = new MapDefinition(typeof(TDestination), typeof(TSource), definition.MemberList, ownerProfile)
        {
            ReverseSourceDefinition = definition
        };
        ownerProfile.Definitions.Add(reverseDef);
        return new MappingExpression<TDestination, TSource>(reverseDef, ownerProfile);
    }

    public IMappingExpression<TSource, TDestination> ForMember<TMember>(
        Expression<Func<TDestination, TMember>> destination,
        Action<IMemberConfigurationExpression<TSource, TDestination, TMember>> configure)
    {
        if (destination.Body is not MemberExpression { Member: PropertyInfo property } member ||
            member.Expression != destination.Parameters[0] || property.SetMethod?.IsPublic != true)
            throw new ArgumentException("Select a direct public writable destination property.", nameof(destination));

        var rule = definition.Rules.TryGetValue(property.Name, out var existing) ? existing : new MemberRule();
        configure(new MemberOptions<TSource, TDestination, TMember>(property, rule));
        definition.Rules[property.Name] = rule;
        return this;
    }

    public IMappingExpression<TSource, TDestination> ForMember(
        string name,
        Action<IMemberConfigurationExpression<TSource, TDestination, object>> memberOptions)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(memberOptions);
        var dstDetails = TypeDetails.Get(typeof(TDestination));
        if (!dstDetails.WritablePropertyMap.TryGetValue(name, out var property))
            throw new AutoMapperConfigurationException($"Cannot find writable property '{name}' on {typeof(TDestination).Name}.");

        var rule = definition.Rules.TryGetValue(property.Name, out var existing) ? existing : new MemberRule();
        memberOptions(new MemberOptions<TSource, TDestination, object>(property, rule));
        definition.Rules[property.Name] = rule;
        return this;
    }

    public void ForAllMembers(Action<IMemberConfigurationExpression<TSource, TDestination, object>> memberOptions)
    {
        ArgumentNullException.ThrowIfNull(memberOptions);
        var dstDetails = TypeDetails.Get(typeof(TDestination));
        foreach (var property in dstDetails.WritableProperties)
        {
            var rule = definition.Rules.TryGetValue(property.Name, out var existing) ? existing : new MemberRule();
            memberOptions(new MemberOptions<TSource, TDestination, object>(property, rule));
            definition.Rules[property.Name] = rule;
        }
    }

    public IMappingExpression<TSource, TDestination> ForPath<TMember>(
        Expression<Func<TDestination, TMember>> destinationMember,
        Action<IPathConfigurationExpression<TSource, TDestination, TMember>> memberOptions)
    {
        ArgumentNullException.ThrowIfNull(destinationMember);
        ArgumentNullException.ThrowIfNull(memberOptions);

        if (!MapperConfigurationExpression.TryExtractMemberChain(destinationMember.Body, destinationMember.Parameters[0], out var chain) ||
            chain.Any(m => m is not PropertyInfo p || p.SetMethod?.IsPublic != true))
            throw new ArgumentException("Select a chain of public writable destination properties.", nameof(destinationMember));

        var propChain = chain.Cast<PropertyInfo>().ToArray();
        var pathKey = string.Join('.', propChain.Select(p => p.Name));
        var options = new PathOptions<TSource, TDestination, TMember>(propChain[^1]);
        memberOptions(options);
        definition.PathRules.RemoveAll(p => p.PathKey == pathKey);
        definition.PathRules.Add(new PathRule(propChain, pathKey, options.Rule, options.PathCondition));
        return this;
    }

    public IMappingExpression<TSource, TDestination> ForSourceMember(
        Expression<Func<TSource, object>> sourceMember,
        Action<ISourceMemberConfigurationExpression> memberOptions)
    {
        ArgumentNullException.ThrowIfNull(sourceMember);
        ArgumentNullException.ThrowIfNull(memberOptions);
        if (!MapperConfigurationExpression.TryExtractMemberChain(sourceMember.Body, sourceMember.Parameters[0], out var chain) ||
            chain.Length != 1)
            throw new ArgumentException("Select a direct source member.", nameof(sourceMember));
        return ForSourceMember(chain[0].Name, memberOptions);
    }

    public IMappingExpression<TSource, TDestination> ForSourceMember(
        string sourceMemberName,
        Action<ISourceMemberConfigurationExpression> memberOptions)
    {
        ArgumentNullException.ThrowIfNull(sourceMemberName);
        ArgumentNullException.ThrowIfNull(memberOptions);
        var opts = new SourceMemberOptions();
        memberOptions(opts);
        if (opts.DoNotValidateFlag)
            definition.IgnoredSourceMembers.Add(sourceMemberName);
        return this;
    }
}

internal sealed class SourceMemberOptions : ISourceMemberConfigurationExpression
{
    public bool DoNotValidateFlag { get; private set; }
    public void DoNotValidate() => DoNotValidateFlag = true;
}

internal sealed class CtorParamOptions<TSource>(string paramName) : ICtorParamConfigurationExpression<TSource>
{
    private LambdaExpression? sourceExpr;
    private Delegate? contextualDelegate;

    public void MapFrom<TMember>(Expression<Func<TSource, TMember>> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        sourceExpr = source;
        contextualDelegate = null;
    }

    public void MapFrom<TMember>(Func<TSource, ResolutionContext, TMember> resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        contextualDelegate = resolver;
        sourceExpr = null;
    }

    public CtorParamRule Build() => new(paramName, sourceExpr, contextualDelegate);
}

internal sealed class PathOptions<TSource, TDestination, TMember>(PropertyInfo leafProperty)
    : IPathConfigurationExpression<TSource, TDestination, TMember>
{
    public MemberRule Rule { get; } = new();
    public Delegate? PathCondition { get; private set; }

    public void MapFrom<TSourceMember>(Expression<Func<TSource, TSourceMember>> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var read = source.Compile();
        Rule.ProducerKind = MemberProducerKind.Expression;
        Rule.SourceType = typeof(TSourceMember);
        Rule.Description = source.Body.ToString();
        Rule.SourceExpression = source;
        Rule.Read = (value, _, _, _) =>
        {
            try { return read((TSource)value); }
            catch (NullReferenceException) { return default(TSourceMember); }
        };
    }

    public void Ignore()
    {
        Rule.ProducerKind = MemberProducerKind.Ignored;
        Rule.SourceType = typeof(void);
        Rule.Description = "ignored";
        Rule.Read = null;
    }

    public void Condition(Func<ConditionParameters<TSource, TDestination, TMember>, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        PathCondition = condition;
        _ = leafProperty;
    }
}

internal sealed class MemberOptions<TSource, TDestination, TMember>(PropertyInfo destinationMember, MemberRule rule)
    : IMemberConfigurationExpression<TSource, TDestination, TMember>
{
    public MemberInfo DestinationMember => destinationMember;

    public void Ignore()
    {
        rule.ProducerKind = MemberProducerKind.Ignored;
        rule.SourceType = typeof(void);
        rule.Description = "ignored";
        rule.Read = null;
        rule.SourceExpression = null;
        rule.TypedContextualResolver = null;
        rule.ResolverOrConverterInstance = null;
        rule.ResolverOrConverterType = null;
    }

    public void MapFrom<TResult>(Func<TSource, TDestination, TMember, ResolutionContext, TResult> resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        rule.ProducerKind = MemberProducerKind.ContextualDelegate;
        rule.SourceType = typeof(TResult);
        rule.Description = "contextual resolver";
        rule.TypedContextualResolver = resolver;
        rule.ContextualResolverArity = 4;
        rule.UsesRuntimeType = typeof(TResult) == typeof(object);
        rule.Read = (source, target, property, context) =>
            resolver((TSource)source, (TDestination)target,
                property.GetMethod is null ? default! : (TMember)property.GetValue(target)!, context);
    }

    public void MapFrom<TResult>(Func<TSource, TDestination, TResult> resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        rule.ProducerKind = MemberProducerKind.ContextualDelegate;
        rule.SourceType = typeof(TResult);
        rule.Description = "resolver";
        rule.TypedContextualResolver = resolver;
        rule.ContextualResolverArity = 2;
        rule.UsesRuntimeType = typeof(TResult) == typeof(object);
        rule.Read = (source, target, _, _) => resolver((TSource)source, (TDestination)target);
    }

    public void MapFrom<TResult>(Func<TSource, TDestination, TMember, TResult> resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        rule.ProducerKind = MemberProducerKind.ContextualDelegate;
        rule.SourceType = typeof(TResult);
        rule.Description = "resolver";
        rule.TypedContextualResolver = resolver;
        rule.ContextualResolverArity = 3;
        rule.UsesRuntimeType = typeof(TResult) == typeof(object);
        rule.Read = (source, target, property, _) =>
            resolver((TSource)source, (TDestination)target,
                property.GetMethod is null ? default! : (TMember)property.GetValue(target)!);
    }

    public void MapFrom<TResult>(Expression<Func<TSource, TResult>> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var read = source.Compile();
        rule.ProducerKind = MemberProducerKind.Expression;
        rule.SourceType = typeof(TResult);
        rule.Description = source.Body.ToString();
        rule.SourceExpression = source;
        rule.UsesRuntimeType = false;
        rule.Read = (value, _, _, _) =>
        {
            try { return read((TSource)value); }
            catch (NullReferenceException) { return default(TResult); }
        };
    }

    public void MapFrom(string sourceMembersPath)
    {
        ArgumentNullException.ThrowIfNull(sourceMembersPath);
        var expr = BuildPathLambda(typeof(TSource), sourceMembersPath);
        rule.ProducerKind = MemberProducerKind.Expression;
        rule.SourceType = expr.ReturnType;
        rule.Description = sourceMembersPath;
        rule.SourceExpression = expr;
        rule.UsesRuntimeType = false;
        var compiled = expr.Compile();
        rule.Read = (value, _, _, _) => compiled.DynamicInvoke(value);
    }

    public void MapFrom(IValueResolver<TSource, TDestination, TMember> valueResolver)
    {
        ArgumentNullException.ThrowIfNull(valueResolver);
        rule.ProducerKind = MemberProducerKind.ValueResolver;
        rule.SourceType = typeof(TMember);
        rule.Description = valueResolver.GetType().Name;
        rule.ResolverOrConverterInstance = valueResolver;
        rule.ResolverOrConverterType = null;
        rule.Read = (source, target, property, context) =>
            valueResolver.Resolve((TSource)source, (TDestination)target,
                property.GetMethod is null ? default! : (TMember)property.GetValue(target)!, context);
    }

    public void MapFrom<TValueResolver>() where TValueResolver : IValueResolver<TSource, TDestination, TMember>
    {
        rule.ProducerKind = MemberProducerKind.ValueResolver;
        rule.SourceType = typeof(TMember);
        rule.Description = typeof(TValueResolver).Name;
        rule.ResolverOrConverterType = typeof(TValueResolver);
        rule.ResolverOrConverterInstance = null;
        rule.Read = (source, target, property, context) =>
            context.CreateService<TValueResolver>().Resolve((TSource)source, (TDestination)target,
                property.GetMethod is null ? default! : (TMember)property.GetValue(target)!, context);
    }

    public void MapFrom<TSourceMember>(
        IMemberValueResolver<TSource, TDestination, TSourceMember, TMember> valueResolver,
        Expression<Func<TSource, TSourceMember>> sourceMember)
    {
        ArgumentNullException.ThrowIfNull(valueResolver);
        ArgumentNullException.ThrowIfNull(sourceMember);
        rule.ProducerKind = MemberProducerKind.MemberValueResolver;
        rule.SourceType = typeof(TMember);
        rule.SourceMemberType = typeof(TSourceMember);
        rule.SourceExpression = sourceMember;
        rule.Description = valueResolver.GetType().Name;
        rule.ResolverOrConverterInstance = valueResolver;
        rule.ResolverOrConverterType = null;
        var compiled = sourceMember.Compile();
        rule.Read = (source, target, property, context) =>
            valueResolver.Resolve((TSource)source, (TDestination)target, compiled((TSource)source),
                property.GetMethod is null ? default! : (TMember)property.GetValue(target)!, context);
    }

    public void MapFrom<TValueResolver, TSourceMember>(Expression<Func<TSource, TSourceMember>> sourceMember)
        where TValueResolver : IMemberValueResolver<TSource, TDestination, TSourceMember, TMember>
    {
        ArgumentNullException.ThrowIfNull(sourceMember);
        rule.ProducerKind = MemberProducerKind.MemberValueResolver;
        rule.SourceType = typeof(TMember);
        rule.SourceMemberType = typeof(TSourceMember);
        rule.SourceExpression = sourceMember;
        rule.Description = typeof(TValueResolver).Name;
        rule.ResolverOrConverterType = typeof(TValueResolver);
        rule.ResolverOrConverterInstance = null;
        var compiled = sourceMember.Compile();
        rule.Read = (source, target, property, context) =>
            context.CreateService<TValueResolver>().Resolve((TSource)source, (TDestination)target, compiled((TSource)source),
                property.GetMethod is null ? default! : (TMember)property.GetValue(target)!, context);
    }

    public void MapFrom<TValueResolver, TSourceMember>(string sourceMemberName)
        where TValueResolver : IMemberValueResolver<TSource, TDestination, TSourceMember, TMember>
    {
        ArgumentNullException.ThrowIfNull(sourceMemberName);
        var expr = BuildPathLambda(typeof(TSource), sourceMemberName);
        rule.ProducerKind = MemberProducerKind.MemberValueResolver;
        rule.SourceType = typeof(TMember);
        rule.SourceMemberType = typeof(TSourceMember);
        rule.SourceExpression = expr;
        rule.SourceMemberName = sourceMemberName;
        rule.Description = typeof(TValueResolver).Name;
        rule.ResolverOrConverterType = typeof(TValueResolver);
        rule.ResolverOrConverterInstance = null;
        var compiled = expr.Compile();
        rule.Read = (source, target, property, context) =>
            context.CreateService<TValueResolver>().Resolve((TSource)source, (TDestination)target,
                (TSourceMember)compiled.DynamicInvoke(source)!,
                property.GetMethod is null ? default! : (TMember)property.GetValue(target)!, context);
    }

    public void ConvertUsing<TValueConverter, TSourceMember>()
        where TValueConverter : IValueConverter<TSourceMember, TMember>
    {
        rule.ProducerKind = MemberProducerKind.ValueConverter;
        rule.SourceType = typeof(TMember);
        rule.SourceMemberType = typeof(TSourceMember);
        rule.SourceMemberName = destinationMember.Name;
        rule.Description = typeof(TValueConverter).Name;
        rule.ResolverOrConverterType = typeof(TValueConverter);
        rule.ResolverOrConverterInstance = null;
        rule.Read = (source, _, _, context) =>
        {
            var srcProp = TypeDetails.Get(typeof(TSource)).ReadablePropertyMap[destinationMember.Name];
            return context.CreateService<TValueConverter>().Convert((TSourceMember)srcProp.GetValue(source)!, context);
        };
    }

    public void ConvertUsing<TValueConverter, TSourceMember>(Expression<Func<TSource, TSourceMember>> sourceMember)
        where TValueConverter : IValueConverter<TSourceMember, TMember>
    {
        ArgumentNullException.ThrowIfNull(sourceMember);
        rule.ProducerKind = MemberProducerKind.ValueConverter;
        rule.SourceType = typeof(TMember);
        rule.SourceMemberType = typeof(TSourceMember);
        rule.SourceExpression = sourceMember;
        rule.Description = typeof(TValueConverter).Name;
        rule.ResolverOrConverterType = typeof(TValueConverter);
        rule.ResolverOrConverterInstance = null;
        var compiled = sourceMember.Compile();
        rule.Read = (source, _, _, context) =>
            context.CreateService<TValueConverter>().Convert(compiled((TSource)source), context);
    }

    public void ConvertUsing<TValueConverter, TSourceMember>(string sourceMemberName)
        where TValueConverter : IValueConverter<TSourceMember, TMember>
    {
        ArgumentNullException.ThrowIfNull(sourceMemberName);
        var expr = BuildPathLambda(typeof(TSource), sourceMemberName);
        rule.ProducerKind = MemberProducerKind.ValueConverter;
        rule.SourceType = typeof(TMember);
        rule.SourceMemberType = typeof(TSourceMember);
        rule.SourceExpression = expr;
        rule.SourceMemberName = sourceMemberName;
        rule.Description = typeof(TValueConverter).Name;
        rule.ResolverOrConverterType = typeof(TValueConverter);
        rule.ResolverOrConverterInstance = null;
        var compiled = expr.Compile();
        rule.Read = (source, _, _, context) =>
            context.CreateService<TValueConverter>().Convert((TSourceMember)compiled.DynamicInvoke(source)!, context);
    }

    public void ConvertUsing<TSourceMember>(IValueConverter<TSourceMember, TMember> valueConverter)
    {
        ArgumentNullException.ThrowIfNull(valueConverter);
        rule.ProducerKind = MemberProducerKind.ValueConverter;
        rule.SourceType = typeof(TMember);
        rule.SourceMemberType = typeof(TSourceMember);
        rule.SourceMemberName = destinationMember.Name;
        rule.Description = valueConverter.GetType().Name;
        rule.ResolverOrConverterInstance = valueConverter;
        rule.ResolverOrConverterType = null;
        rule.Read = (source, _, _, context) =>
        {
            var srcProp = TypeDetails.Get(typeof(TSource)).ReadablePropertyMap[destinationMember.Name];
            return valueConverter.Convert((TSourceMember)srcProp.GetValue(source)!, context);
        };
    }

    public void ConvertUsing<TSourceMember>(
        IValueConverter<TSourceMember, TMember> valueConverter,
        Expression<Func<TSource, TSourceMember>> sourceMember)
    {
        ArgumentNullException.ThrowIfNull(valueConverter);
        ArgumentNullException.ThrowIfNull(sourceMember);
        rule.ProducerKind = MemberProducerKind.ValueConverter;
        rule.SourceType = typeof(TMember);
        rule.SourceMemberType = typeof(TSourceMember);
        rule.SourceExpression = sourceMember;
        rule.Description = valueConverter.GetType().Name;
        rule.ResolverOrConverterInstance = valueConverter;
        rule.ResolverOrConverterType = null;
        var compiled = sourceMember.Compile();
        rule.Read = (source, _, _, context) => valueConverter.Convert(compiled((TSource)source), context);
    }

    public void ConvertUsing<TSourceMember>(IValueConverter<TSourceMember, TMember> valueConverter, string sourceMemberName)
    {
        ArgumentNullException.ThrowIfNull(valueConverter);
        ArgumentNullException.ThrowIfNull(sourceMemberName);
        var expr = BuildPathLambda(typeof(TSource), sourceMemberName);
        rule.ProducerKind = MemberProducerKind.ValueConverter;
        rule.SourceType = typeof(TMember);
        rule.SourceMemberType = typeof(TSourceMember);
        rule.SourceExpression = expr;
        rule.SourceMemberName = sourceMemberName;
        rule.Description = valueConverter.GetType().Name;
        rule.ResolverOrConverterInstance = valueConverter;
        rule.ResolverOrConverterType = null;
        var compiled = expr.Compile();
        rule.Read = (source, _, _, context) => valueConverter.Convert((TSourceMember)compiled.DynamicInvoke(source)!, context);
    }

    public void NullSubstitute(object? nullSubstitute)
    {
        rule.HasNullSubstitute = true;
        rule.NullSubstituteValue = nullSubstitute;
    }

    public void SetMappingOrder(int mappingOrder) => rule.MappingOrder = mappingOrder;

    public void AllowNull() => rule.AllowNullCollection = true;
    public void DoNotAllowNull() => rule.AllowNullCollection = false;
    public void UseDestinationValue() { }
    public void DoNotUseDestinationValue() { }

    public void Condition(Func<TSource, TDestination, TMember, TMember, ResolutionContext, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        (rule.Conditions ??= []).Add(new(condition, typeof(TMember), ConditionKind.SrcDstMemberDestMemberCtx));
    }

    public void Condition(Func<TSource, TDestination, TMember, TMember, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        (rule.Conditions ??= []).Add(new(condition, typeof(TMember), ConditionKind.SrcDstMemberDestMember));
    }

    public void Condition(Func<TSource, TDestination, TMember, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        (rule.Conditions ??= []).Add(new(condition, typeof(TMember), ConditionKind.SrcDstMember));
    }

    public void Condition(Func<TSource, TDestination, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        (rule.Conditions ??= []).Add(new(condition, typeof(TMember), ConditionKind.SrcDst));
    }

    public void Condition(Func<TSource, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        (rule.Conditions ??= []).Add(new(condition, typeof(TMember), ConditionKind.Src));
    }

    public void PreCondition(Func<TSource, TDestination, ResolutionContext, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        (rule.PreConditions ??= []).Add(new(condition, PreConditionKind.SrcDstCtx));
    }

    public void PreCondition(Func<TSource, ResolutionContext, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        (rule.PreConditions ??= []).Add(new(condition, PreConditionKind.SrcCtx));
    }

    public void PreCondition(Func<TSource, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        (rule.PreConditions ??= []).Add(new(condition, PreConditionKind.Src));
    }

    public void PreCondition(Func<ResolutionContext, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        (rule.PreConditions ??= []).Add(new(condition, PreConditionKind.Ctx));
    }

    private static LambdaExpression BuildPathLambda(Type sourceType, string path)
    {
        var param = Expression.Parameter(sourceType, "s");
        Expression current = param;
        foreach (var part in path.Split('.'))
        {
            var prop = TypeDetails.Get(current.Type).ReadablePropertyMap.TryGetValue(part, out var found)
                ? found
                : throw new AutoMapperConfigurationException($"Cannot find readable member '{part}' on {current.Type.Name}.");
            current = Expression.Property(current, prop);
        }
        return Expression.Lambda(current, param);
    }
}
