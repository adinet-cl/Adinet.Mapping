using NUnit.Framework;

namespace Compatibility;

// Intentionally no using AutoMapper: both forms must bind to instance methods.
public class QualifiedMapperTests
{
    public record Input(int Value);
    public class Output { public int Value { get; set; } }
    public class Tagged { public string? Label { get; set; } }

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
