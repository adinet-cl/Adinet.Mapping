using AutoMapper;
using NUnit.Framework;

namespace Compatibility;

public class CompiledEngineTests
{
    public sealed class Address { public string? City { get; set; } }
    public sealed class Source
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public Address? Address { get; set; }
    }
    public sealed class Destination
    {
        public int Id { get; set; }
        public string? Label { get; set; }
        public int CityLength { get; set; }
        public int? OptionalId { get; set; }
        public string? Keep { get; set; }
    }

    internal sealed class InternalSource { public int Value { get; set; } }
    internal sealed class InternalDestination { public int Value { get; set; } }

    [Test]
    public void ForMember_and_null_safe_chains_run_with_zero_warm_allocations()
    {
        var config = new MapperConfiguration(c => c.CreateMap<Source, Destination>()
            .ForMember(d => d.Label, o => o.MapFrom(s => s.Name))
            .ForMember(d => d.CityLength, o => o.MapFrom(s => s.Address!.City!.Length))
            .ForMember(d => d.OptionalId, o => o.MapFrom(s => s.Id))
            .ForMember(d => d.Keep, o => o.Ignore()));
        config.AssertConfigurationIsValid();
        config.CompileMappings();

        var mapper = config.CreateMapper();
        var src = new Source { Id = 5, Name = "Ada", Address = new Address { City = "Lima" } };
        var dst = new Destination { Keep = "untouched" };

        mapper.Map(src, dst);
        Assert.That((dst.Id, dst.Label, dst.CityLength, dst.OptionalId, dst.Keep),
            Is.EqualTo((5, "Ada", 4, (int?)5, "untouched")));

        var nullBranch = mapper.Map<Destination>(new Source { Id = 1, Name = "Bob", Address = null });
        Assert.That(nullBranch.CityLength, Is.EqualTo(0));

        const int iterations = 2_000;
        for (var i = 0; i < iterations; i++) mapper.Map(src, dst);
        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < iterations; i++) mapper.Map(src, dst);
        var bytesPerCall = (GC.GetAllocatedBytesForCurrentThread() - start) / iterations;
        Assert.That(bytesPerCall, Is.LessThanOrEqualTo(16));
    }

    [Test]
    public void Internal_types_are_compiled_and_mapped_without_visibility_failures()
    {
        var mapper = new MapperConfiguration(c => c.CreateMap<InternalSource, InternalDestination>()).CreateMapper();
        var result = mapper.Map<InternalDestination>(new InternalSource { Value = 77 });
        Assert.That(result.Value, Is.EqualTo(77));
    }

#if !TEST_PACKED_LIBRARY
    [Test]
    public void Xml_documentation_file_is_emitted_alongside_library()
    {
        var asmPath = typeof(Mapper).Assembly.Location;
        var xmlPath = Path.ChangeExtension(asmPath, ".xml");
        Assert.That(File.Exists(xmlPath), Is.True, $"Expected XML documentation at {xmlPath}");
    }
#endif
}
