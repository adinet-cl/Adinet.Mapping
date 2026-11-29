using AutoMapper;
using NUnit.Framework;

namespace Compatibility;

public class PlanDispatchTests
{
    public class Parent { public int Value { get; set; } }
    public sealed class Child : Parent;
    public sealed class Input
    {
        public Parent? Nested { get; set; }
        public int? Optional { get; set; }
        public string? Label { get; set; }
    }
    public sealed class Output
    {
        public Parent? Nested { get; set; }
        public int? Optional { get; set; }
        public string? Label { get; set; }
    }

    [TestCase(false, 42)]
    [TestCase(true, 43)]
    public void Registered_maps_take_priority_even_when_the_value_is_assignable(bool registerRuntime, int expected)
    {
        var mapper = new MapperConfiguration(cfg =>
        {
            cfg.CreateMap<Input, Output>();
            cfg.CreateMap<Parent, Parent>().ForMember(d => d.Value, o => o.MapFrom(s => s.Value + 1));
            if (registerRuntime)
                cfg.CreateMap<Child, Parent>().ForMember(d => d.Value, o => o.MapFrom(s => s.Value + 2));
        }).CreateMapper();
        var value = new Child { Value = 41 };
        var result = mapper.Map<Output>(new Input { Nested = value, Optional = 7, Label = "fixture" });
        Assert.That(result.Nested, Is.Not.SameAs(value));
        Assert.That(result.Nested!.Value, Is.EqualTo(expected));
        Assert.That((result.Optional, result.Label), Is.EqualTo(((int?)7, "fixture")));
        Assert.That(mapper.Map<Output>(new Input()).Optional, Is.Null);
    }
}
