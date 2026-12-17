using System.Reflection;
using AutoMapper;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Extension methods for registering Adinet.Mapping (AutoMapper API) with <see cref="IServiceCollection"/>.</summary>
public static class ServiceCollectionExtensions
{
    private static readonly Type[] OpenGenericServiceInterfaces =
    [
        typeof(IValueResolver<,,>),
        typeof(IMemberValueResolver<,,,>),
        typeof(ITypeConverter<,>),
        typeof(IValueConverter<,>),
        typeof(IMappingAction<,>)
    ];

    /// <summary>Registers AutoMapper services using the specified configuration action.</summary>
    public static IServiceCollection AddAutoMapper(
        this IServiceCollection services,
        Action<IMapperConfigurationExpression> configAction) =>
        AddAutoMapperClasses(services, (_, cfg) => configAction(cfg), Array.Empty<Assembly>(), ServiceLifetime.Transient);

    /// <summary>Registers AutoMapper services using the specified service-provider configuration action.</summary>
    public static IServiceCollection AddAutoMapper(
        this IServiceCollection services,
        Action<IServiceProvider, IMapperConfigurationExpression> configAction) =>
        AddAutoMapperClasses(services, configAction, Array.Empty<Assembly>(), ServiceLifetime.Transient);

    /// <summary>Scans the specified assemblies for profiles and registers AutoMapper services.</summary>
    public static IServiceCollection AddAutoMapper(
        this IServiceCollection services,
        params Assembly[] assemblies) =>
        AddAutoMapperClasses(services, null, assemblies, ServiceLifetime.Transient);

    /// <summary>Scans the specified assemblies and applies <paramref name="configAction"/>.</summary>
    public static IServiceCollection AddAutoMapper(
        this IServiceCollection services,
        Action<IMapperConfigurationExpression> configAction,
        params Assembly[] assemblies) =>
        AddAutoMapperClasses(services, (_, cfg) => configAction(cfg), assemblies, ServiceLifetime.Transient);

    /// <summary>Scans the specified assemblies and applies <paramref name="configAction"/> with <see cref="IServiceProvider"/>.</summary>
    public static IServiceCollection AddAutoMapper(
        this IServiceCollection services,
        Action<IServiceProvider, IMapperConfigurationExpression> configAction,
        params Assembly[] assemblies) =>
        AddAutoMapperClasses(services, configAction, assemblies, ServiceLifetime.Transient);

    /// <summary>Scans the specified assemblies with the given <see cref="ServiceLifetime"/>.</summary>
    public static IServiceCollection AddAutoMapper(
        this IServiceCollection services,
        IEnumerable<Assembly> assemblies,
        ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddAutoMapperClasses(services, null, assemblies, serviceLifetime);

    /// <summary>Scans the specified assemblies and applies <paramref name="configAction"/> with the given <see cref="ServiceLifetime"/>.</summary>
    public static IServiceCollection AddAutoMapper(
        this IServiceCollection services,
        Action<IMapperConfigurationExpression> configAction,
        IEnumerable<Assembly> assemblies,
        ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddAutoMapperClasses(services, (_, cfg) => configAction(cfg), assemblies, serviceLifetime);

    /// <summary>Scans the specified assemblies and applies <paramref name="configAction"/> with <see cref="IServiceProvider"/> and <see cref="ServiceLifetime"/>.</summary>
    public static IServiceCollection AddAutoMapper(
        this IServiceCollection services,
        Action<IServiceProvider, IMapperConfigurationExpression> configAction,
        IEnumerable<Assembly> assemblies,
        ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddAutoMapperClasses(services, configAction, assemblies, serviceLifetime);

    /// <summary>Scans the assemblies containing <paramref name="profileAssemblyMarkerTypes"/> for profiles.</summary>
    public static IServiceCollection AddAutoMapper(
        this IServiceCollection services,
        params Type[] profileAssemblyMarkerTypes) =>
        AddAutoMapperClasses(services, null, profileAssemblyMarkerTypes.Select(t => t.Assembly), ServiceLifetime.Transient);

    /// <summary>Scans the assemblies containing <paramref name="profileAssemblyMarkerTypes"/> and applies <paramref name="configAction"/>.</summary>
    public static IServiceCollection AddAutoMapper(
        this IServiceCollection services,
        Action<IMapperConfigurationExpression> configAction,
        params Type[] profileAssemblyMarkerTypes) =>
        AddAutoMapperClasses(services, (_, cfg) => configAction(cfg), profileAssemblyMarkerTypes.Select(t => t.Assembly), ServiceLifetime.Transient);

    /// <summary>Scans the assemblies containing <paramref name="profileAssemblyMarkerTypes"/> and applies <paramref name="configAction"/>.</summary>
    public static IServiceCollection AddAutoMapper(
        this IServiceCollection services,
        Action<IServiceProvider, IMapperConfigurationExpression> configAction,
        params Type[] profileAssemblyMarkerTypes) =>
        AddAutoMapperClasses(services, configAction, profileAssemblyMarkerTypes.Select(t => t.Assembly), ServiceLifetime.Transient);

    /// <summary>Scans the assemblies containing <paramref name="profileAssemblyMarkerTypes"/> with the given <see cref="ServiceLifetime"/>.</summary>
    public static IServiceCollection AddAutoMapper(
        this IServiceCollection services,
        IEnumerable<Type> profileAssemblyMarkerTypes,
        ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddAutoMapperClasses(services, null, profileAssemblyMarkerTypes.Select(t => t.Assembly), serviceLifetime);

    /// <summary>Scans the assemblies containing <paramref name="profileAssemblyMarkerTypes"/> and applies <paramref name="configAction"/>.</summary>
    public static IServiceCollection AddAutoMapper(
        this IServiceCollection services,
        Action<IMapperConfigurationExpression> configAction,
        IEnumerable<Type> profileAssemblyMarkerTypes,
        ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddAutoMapperClasses(services, (_, cfg) => configAction(cfg), profileAssemblyMarkerTypes.Select(t => t.Assembly), serviceLifetime);

    /// <summary>Scans the assemblies containing <paramref name="profileAssemblyMarkerTypes"/> and applies <paramref name="configAction"/>.</summary>
    public static IServiceCollection AddAutoMapper(
        this IServiceCollection services,
        Action<IServiceProvider, IMapperConfigurationExpression> configAction,
        IEnumerable<Type> profileAssemblyMarkerTypes,
        ServiceLifetime serviceLifetime = ServiceLifetime.Transient) =>
        AddAutoMapperClasses(services, configAction, profileAssemblyMarkerTypes.Select(t => t.Assembly), serviceLifetime);

    private static IServiceCollection AddAutoMapperClasses(
        IServiceCollection services,
        Action<IServiceProvider, IMapperConfigurationExpression>? configAction,
        IEnumerable<Assembly> assembliesToScan,
        ServiceLifetime serviceLifetime)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assembliesToScan);

        var distinctAssemblies = assembliesToScan.Distinct().ToArray();

        foreach (var assembly in distinctAssemblies)
        {
            foreach (var typeInfo in assembly.DefinedTypes)
            {
                if (typeInfo.IsAbstract || typeInfo.IsInterface || typeInfo.ContainsGenericParameters)
                    continue;

                var type = typeInfo.AsType();
                if (ImplementsAnyMappingService(type))
                    services.TryAddTransient(type);
            }
        }

        services.AddSingleton(new Registration(configAction, distinctAssemblies));

        services.TryAddSingleton<IConfigurationProvider>(sp =>
        {
            var expr = new MapperConfigurationExpression();
            var registrations = sp.GetServices<Registration>().ToArray();
            foreach (var registration in registrations)
                registration.Configure?.Invoke(sp, expr);
            expr.AddMaps(registrations.SelectMany(r => r.Assemblies));
            return new MapperConfiguration(expr);
        });

        services.TryAdd(new ServiceDescriptor(
            typeof(IMapper),
            sp => sp.GetRequiredService<IConfigurationProvider>()
                .CreateMapper(type => sp.GetService(type) ?? ActivatorUtilities.CreateInstance(sp, type)),
            serviceLifetime));

        return services;
    }

    private static bool ImplementsAnyMappingService(Type type)
    {
        foreach (var iface in type.GetInterfaces())
        {
            if (!iface.IsGenericType) continue;
            var def = iface.GetGenericTypeDefinition();
            for (var i = 0; i < OpenGenericServiceInterfaces.Length; i++)
            {
                if (def == OpenGenericServiceInterfaces[i])
                    return true;
            }
        }
        return false;
    }

    private sealed record Registration(
        Action<IServiceProvider, IMapperConfigurationExpression>? Configure,
        Assembly[] Assemblies);
}
