using AutoMapper;
using Contract;
using NUnit.Framework;

namespace Compatibility;

public class DiagnosticsTests
{
    [Test]
    public void Explain_shows_origins_rules_and_a_fix_without_running_the_map()
    {
        var config = new MapperConfiguration(c => c.CreateMap<Person, PersonDto>()
            .ForMember(d => d.Label, o => o.MapFrom(s => s.Name))
            .ForMember(d => d.City, o => o.Ignore()));
        var plan = config.ExplainMap<Person, PersonDto>();
        Assert.That(plan, Does.Contain("Id <- Id"));
        Assert.That(plan, Does.Contain("Label <- s.Name"));
        Assert.That(plan, Does.Contain("City: ignored"));
        Assert.That(plan, Does.Contain("LocalNote: unmapped"));
        Assert.That(Assert.Throws<AutoMapperConfigurationException>(config.AssertConfigurationIsValid)!.Message,
            Does.Contain("ForMember").And.Contain("LocalNote"));
    }
}
