using NUnit.Framework;

namespace Compatibility;

// Intentionally no using AutoMapper: both forms must bind to instance methods.
public class QualifiedMapperTests
{
    public record Input(int Value);
    public class Output { public int Value { get; set; } }
    public class Tagged { public string? Label { get; set; } }
    public struct Initialized
    {
        public Initialized() { Status = "new"; }
        public string? Status { get; set; }
        public string? Label { get; set; }
    }

    [Test]
    public void Typed_options_construct_new_structs_but_preserve_existing_structs()
    {
        var config = new AutoMapper.MapperConfiguration(c => c.CreateMap<Input, Initialized>()
            .ForMember(d => d.Status, o => o.Ignore())
            .ForMember(d => d.Label, o => o.MapFrom((s, d, old, ctx) => (string)ctx.Items["label"])));
        var concrete = new AutoMapper.Mapper(config);
        AutoMapper.IMapper contract = concrete;
        var source = new Input(42);
        static void Configure(AutoMapper.IMappingOperationOptions<Input, Initialized> o) => o.Items["label"] = "ok";
        foreach (var result in new[] { concrete.Map<Input, Initialized>(source, Configure),
            contract.Map<Input, Initialized>(source, Configure),
            AutoMapper.MapperOptionsExtensions.Map<Input, Initialized>(contract, source, Configure) })
        {
            Assert.That(result.Status, Is.EqualTo("new"));
            Assert.That(result.Label, Is.EqualTo("ok"));
        }
        var existing = contract.Map(source, default(Initialized), Configure);
        Assert.That(existing.Status, Is.Null);
        Assert.That(existing.Label, Is.EqualTo("ok"));
    }

    [Test]
    public void Both_receiver_types_accept_null_destinations_and_typed_options()
    {
        var config = new AutoMapper.MapperConfiguration(c =>
        {
            c.CreateMap<Input, Output>();
            c.CreateMap<Input, Tagged>().ForMember(d => d.Label,
                o => o.MapFrom((s, d, old, ctx) => (string)ctx.Items["tag"]));
        });
        var source = new Input(42);
        AutoMapper.IMapper contract = config.CreateMapper();
        AutoMapper.Mapper concrete = new(config);
        Assert.That(contract.Map<Input, Output>(source, null!).Value, Is.EqualTo(42));
        Assert.That(concrete.Map<Input, Output>(source, null!).Value, Is.EqualTo(42));
        Assert.That(contract.Map<Input, Tagged>(source, o => o.Items["tag"] = "interface").Label, Is.EqualTo("interface"));
        Assert.That(concrete.Map<Input, Tagged>(source, o => o.Items["tag"] = "class").Label, Is.EqualTo("class"));
    }
}
