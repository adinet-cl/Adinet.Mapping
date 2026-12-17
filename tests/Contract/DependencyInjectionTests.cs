using AutoMapper;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Contract;

public class DependencyInjectionTests
{
    public interface IPrefixService
    {
        string Prefix { get; }
    }

    public sealed class FixedPrefixService : IPrefixService
    {
        public string Prefix => "DI";
    }

    public sealed class DiSource
    {
        public string Name { get; set; } = "";
    }

    public sealed class DiDestination
    {
        public string? FormattedName { get; set; }
    }

    public sealed class DiValueResolver(IPrefixService prefixService)
        : IValueResolver<DiSource, DiDestination, string?>
    {
        public string? Resolve(DiSource source, DiDestination destination, string? destMember, ResolutionContext context) =>
            $"{prefixService.Prefix}:{source.Name}";
    }

    public sealed class DiProfile : Profile
    {
        public DiProfile() => CreateMap<DiSource, DiDestination>()
            .ForMember(d => d.FormattedName, o => o.MapFrom<DiValueResolver>());
    }

    [Test]
    public void AddAutoMapper_supports_assembly_config_provider_lifetime_and_DI_resolvers()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IPrefixService, FixedPrefixService>();
        services.AddAutoMapper(typeof(DiProfile).Assembly);

        using var provider = services.BuildServiceProvider();
        var mapper = provider.GetRequiredService<IMapper>();
        var result = mapper.Map<DiDestination>(new DiSource { Name = "Ada" });
        Assert.That(result.FormattedName, Is.EqualTo("DI:Ada"));

        var noMarkerServices = new ServiceCollection();
        noMarkerServices.AddAutoMapper(cfg => cfg.CreateMap<DiSource, DiDestination>()
            .ForMember(d => d.FormattedName, o => o.MapFrom(s => s.Name)));
        using var noMarkerProvider = noMarkerServices.BuildServiceProvider();
        Assert.That(noMarkerProvider.GetRequiredService<IMapper>().Map<DiDestination>(new DiSource { Name = "Grace" }).FormattedName,
            Is.EqualTo("Grace"));

        var singletonServices = new ServiceCollection();
        singletonServices.AddSingleton<IPrefixService, FixedPrefixService>();
        singletonServices.AddAutoMapper(
            (sp, cfg) => cfg.AddProfile<DiProfile>(),
            [typeof(DiProfile).Assembly],
            ServiceLifetime.Singleton);
        using var singletonProvider = singletonServices.BuildServiceProvider();
        Assert.That(singletonProvider.GetRequiredService<IMapper>(),
            Is.SameAs(singletonProvider.GetRequiredService<IMapper>()));
    }
}
