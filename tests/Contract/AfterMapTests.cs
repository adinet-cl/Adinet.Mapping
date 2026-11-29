using AutoMapper;
using NUnit.Framework;

namespace Contract;

public class AfterMapTests
{
    public record Input(int Value);
    public class Output
    {
        public int Value { get; set; }
        public string? Label { get; set; }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Configured_actions_run_after_member_mapping_in_order_with_the_call_context(bool useExisting)
    {
        var configuration = new MapperConfiguration(c => c.CreateMap<Input, Output>()
            .ForMember(d => d.Value, o => o.MapFrom(s => s.Value + 1))
            .ForMember(d => d.Label, o => o.Ignore())
            .AfterMap(SetLabel)
            .AfterMap((s, d, ctx) => d.Label += (string)ctx.Items["suffix"]));
        configuration.AssertConfigurationIsValid();
        var mapper = configuration.CreateMapper();
        var source = new Input(41);
        var existing = new Output { Value = -1, Label = "old" };

        var result = useExisting
            ? mapper.Map(source, existing, options => options.Items["suffix"] = " existing")
            : mapper.Map<Output>(source, options => options.Items["suffix"] = " new");

        if (useExisting) Assert.That(result, Is.SameAs(existing));
        Assert.That(result.Value, Is.EqualTo(42));
        Assert.That(result.Label, Is.EqualTo(useExisting ? "41/42 existing" : "41/42 new"));
    }

    private static void SetLabel(Input source, Output destination, ResolutionContext context) =>
        destination.Label = $"{source.Value}/{destination.Value}";

    public struct ValueOutput
    {
        public int Value { get; set; }
        public void Normalize() => Value = 0;
    }

    [Test]
    public void Struct_destination_is_passed_by_value_to_the_callback()
    {
        int? observed = null;
        var mapper = new MapperConfiguration(c => c.CreateMap<Input, ValueOutput>()
            .ForMember(d => d.Value, o => o.MapFrom(s => s.Value + 1))
            .AfterMap((s, d, ctx) =>
            {
                observed = d.Value;
                d.Normalize();
            })).CreateMapper();

        var result = mapper.Map<ValueOutput>(new Input(41));
        Assert.That(observed, Is.EqualTo(42));
        Assert.That(result.Value, Is.EqualTo(42));
    }
}
