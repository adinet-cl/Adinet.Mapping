using AutoMapper;
using NUnit.Framework;

namespace Compatibility;

public class CollectionShapeTests
{
    public sealed class Input { public int Value { get; set; } }
    public sealed class ScalarOutput { public int Value { get; set; } }
    public sealed class NullableOutput { public int? Value { get; set; } }
    public sealed class NestedInput { public Input? Nested { get; set; } public Input[]? Items { get; set; } }
    public sealed class NestedOutput { public Input? Nested { get; set; } public Input[]? Items { get; set; } }

    [Test]
    public void Nullable_members_do_not_allocate_collection_metadata_per_value()
    {
        var mapper = new MapperConfiguration(c =>
        {
            c.CreateMap<Input, ScalarOutput>();
            c.CreateMap<Input, NullableOutput>();
        }).CreateMapper();
        var source = new Input { Value = 42 };
        Assert.That(mapper.Map<NullableOutput>(source).Value, Is.EqualTo(42));

        Func<ScalarOutput> scalar = () => mapper.Map<ScalarOutput>(source);
        Func<NullableOutput> nullable = () => mapper.Map<NullableOutput>(source);
        _ = Measure(scalar);
        _ = Measure(nullable);
        var extraBytesPerMap = Measure(nullable) - Measure(scalar);

        // Permit extra boxing/object padding, but not the type-argument
        // arrays from reclassifying Nullable<T> on each mapping call.
        Assert.That(extraBytesPerMap, Is.LessThanOrEqualTo(64));
    }

    [Test]
    public void Collection_and_assignable_members_still_use_registered_element_maps()
    {
        var mapper = new MapperConfiguration(c =>
        {
            c.CreateMap<Input, Input>();
            c.CreateMap<NestedInput, NestedOutput>();
        }).CreateMapper();
        var item = new Input { Value = 42 };
        var output = mapper.Map<NestedOutput>(new NestedInput { Nested = item, Items = [item] });

        Assert.That(output.Nested, Is.Not.SameAs(item));
        Assert.That(output.Nested!.Value, Is.EqualTo(42));
        Assert.That(output.Items!.Single(), Is.Not.SameAs(item));
        Assert.That(output.Items!.Single().Value, Is.EqualTo(42));
        Assert.That(mapper.Map<NestedOutput>(new NestedInput()).Items, Is.Empty);
    }

    private static long Measure<T>(Func<T> map)
    {
        const int iterations = 2_000;
        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < iterations; i++) GC.KeepAlive(map());
        return (GC.GetAllocatedBytesForCurrentThread() - start) / iterations;
    }
}
