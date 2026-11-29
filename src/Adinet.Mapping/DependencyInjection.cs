using System.Reflection;
using AutoMapper;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

public static class AdinetMappingServiceCollectionExtensions
{
    public static IServiceCollection AddAutoMapper(this IServiceCollection services, params Type[] markers) =>
        AddAutoMapper(services, _ => { }, markers);

    public static IServiceCollection AddAutoMapper(this IServiceCollection services,
        Action<IMapperConfigurationExpression> configure, params Type[] markers)
    {
        services.AddSingleton(new Registration(configure, markers.Select(m => m.Assembly).Distinct().ToArray()));
        services.TryAddSingleton<IConfigurationProvider>(sp => new MapperConfiguration(cfg =>
        {
            var registrations = sp.GetServices<Registration>().ToArray();
            foreach (var registration in registrations) registration.Configure(cfg);
            cfg.AddMaps(registrations.SelectMany(r => r.Assemblies).ToArray());
        }));
        services.TryAddTransient<IMapper>(sp => sp.GetRequiredService<IConfigurationProvider>().CreateMapper());
        return services;
    }

    private sealed record Registration(Action<IMapperConfigurationExpression> Configure, Assembly[] Assemblies);
}
