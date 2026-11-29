using AutoMapper;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Contract;

public record Address(string City);
public class Person
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public Address? Address { get; set; }
}
public class PersonDto
{
    public int Id { get; set; }
    public string? Label { get; set; }
    public string? City { get; set; }
    public string? LocalNote { get; set; }
}
public class PersonProfile : Profile
{
    public PersonProfile() => CreateMap<Person, PersonDto>()
        .ForMember(d => d.Label, o => o.MapFrom(s => s.Name))
        .ForMember(d => d.City, o => o.MapFrom(s => s.Address!.City))
        .ForMember(d => d.LocalNote, o => o.Ignore());
}

public class MigrationTests
{
    [OneTimeSetUp]
    public void ReportTestHost() =>
        TestContext.Progress.WriteLine($"Test host: {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}");

    private readonly MapperConfiguration configuration = new(c => c.AddProfile<PersonProfile>());
    private static Person Example() => new() { Id = 7, Name = "Ada", Address = new("Lima") };

    [Test]
    public void Profile_maps_by_convention_and_expression()
    {
        configuration.AssertConfigurationIsValid();
        var result = configuration.CreateMapper().Map<PersonDto>(Example());
        Assert.That((result.Id, result.Label, result.City, result.LocalNote), Is.EqualTo((7, "Ada", "Lima", (string?)null)));
    }

    [Test]
    public void Maps_onto_the_same_object_without_touching_ignored_properties()
    {
        var target = new PersonDto { LocalNote = "keep" };
        var result = configuration.CreateMapper().Map(Example(), target);
        Assert.That(result, Is.SameAs(target));
        Assert.That((target.Id, target.LocalNote), Is.EqualTo((7, "keep")));
    }

    [Test]
    public void Null_source_and_null_member_path_are_supported()
    {
        var mapper = configuration.CreateMapper();
        Assert.That(mapper.Map<PersonDto>(null!), Is.Null);
        Assert.That(mapper.Map<Person, PersonDto>(new Person()).City, Is.Null);
    }

    [Test]
    public void Nested_map_and_list_reuse_the_element_profile()
    {
        var config = new MapperConfiguration(c => { c.AddProfile<PersonProfile>(); c.CreateMap<Group, GroupDto>(); });
        config.AssertConfigurationIsValid();
        var dto = config.CreateMapper().Map<GroupDto>(new Group { Owner = Example(), Members = [Example()] });
        Assert.That((dto.Owner!.Label, dto.Members!.Single().City), Is.EqualTo(("Ada", "Lima")));
        Assert.That(config.CreateMapper().Map<GroupDto>(new Group()).Members, Is.Empty);
    }

    [Test]
    public void Missing_map_and_unmapped_configuration_are_reported()
    {
        Assert.Throws<AutoMapperMappingException>(() => configuration.CreateMapper().Map<GroupDto>(Example()));
        var bad = new MapperConfiguration(c => c.CreateMap<Person, PersonDto>());
        Assert.Throws<AutoMapperConfigurationException>(bad.AssertConfigurationIsValid);
    }

    [Test]
    public void AspNet_registration_discovers_a_profile_from_a_marker_type()
    {
        var services = new ServiceCollection();
        services.AddAutoMapper(typeof(PersonProfile));
        using var provider = services.BuildServiceProvider();
        var result = provider.GetRequiredService<IMapper>().Map<PersonDto>(Example());
        Assert.That(result.Label, Is.EqualTo("Ada"));
    }
}

public class Group { public Person? Owner { get; set; } public List<Person>? Members { get; set; } }
public class GroupDto { public PersonDto? Owner { get; set; } public List<PersonDto>? Members { get; set; } }
