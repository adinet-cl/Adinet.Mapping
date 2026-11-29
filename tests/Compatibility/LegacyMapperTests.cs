using AutoMapper;
using NUnit.Framework;

namespace Compatibility;

public class LegacyMapperTests
{
    public sealed class Input { public int Value { get; set; } }
    public sealed class Output { public int Value { get; set; } }

    [Test]
    public void Existing_decorator_can_implement_only_the_original_contract()
    {
        var configuration = new MapperConfiguration(c => c.CreateMap<Input, Output>());
        IMapper mapper = new LegacyMapper(configuration.CreateMapper());
        var source = new Input { Value = 42 };
        var target = new Output();
        Assert.That(mapper.ConfigurationProvider, Is.SameAs(configuration));
        Assert.That(mapper.Map<Output>(source).Value, Is.EqualTo(42));
        Assert.That(mapper.Map<Input, Output>(source).Value, Is.EqualTo(42));
        Assert.That(mapper.Map(source, target), Is.SameAs(target));
        Assert.That(target.Value, Is.EqualTo(42));
        Assert.Throws<NotSupportedException>(() => mapper.Map<Output>(source, _ => { }));
        Assert.Throws<NotSupportedException>(() => mapper.Map(source, target, _ => { }));
        Assert.Throws<NotSupportedException>(() => mapper.Map<Input, Output>(source, _ => { }));
    }

    private sealed class LegacyMapper(IMapper inner) : IMapper
    {
        public IConfigurationProvider ConfigurationProvider => inner.ConfigurationProvider;
        public TDestination Map<TDestination>(object? source) => inner.Map<TDestination>(source);
        public TDestination Map<TSource, TDestination>(TSource source) => inner.Map<TSource, TDestination>(source);
        public TDestination Map<TSource, TDestination>(TSource source, TDestination destination) =>
            inner.Map(source, destination);
    }
}
