using System.Reflection;
using AutoMapper;
using NUnit.Framework;

namespace Compatibility;

public class CompiledConventionTests
{
    public sealed class Source { public int Id { get; set; } public int Count { get; set; } public decimal? Rate { get; set; } }
    public sealed class Destination { public int Id { get; set; } public int Count { get; set; } public decimal? Rate { get; set; } }
    public sealed class ThrowingSource { public int Id => throw new InvalidOperationException("fixture"); }
    public sealed class ThrowingDestination { public int Id { get; set; } }

    [Test]
    public void Typed_assignments_do_not_box_each_mapped_value()
    {
        var mapper = new MapperConfiguration(c => c.CreateMap<Source, Destination>()).CreateMapper();
        var source = new Source { Id = 42, Count = 7, Rate = 0.5m };
        var target = new Destination();
        Assert.That(mapper.Map(source, target), Is.SameAs(target));
        Assert.That((target.Id, target.Count, target.Rate), Is.EqualTo((42, 7, (decimal?)0.5m)));
        source.Rate = null;
        mapper.Map(source, target);
        Assert.That(target.Rate, Is.Null);

        const int n = 2_000;
        for (var i = 0; i < n; i++) mapper.Map(source, target);
        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < n; i++) mapper.Map(source, target);
        Assert.That((GC.GetAllocatedBytesForCurrentThread() - start) / n, Is.LessThanOrEqualTo(16));
    }

    [Test]
    public async Task First_use_from_multiple_threads_keeps_destinations_separate()
    {
        var mapper = new MapperConfiguration(c => c.CreateMap<Source, Destination>()).CreateMapper();
        var results = await Task.WhenAll(Enumerable.Range(1, 24)
            .Select(id => Task.Run(() => mapper.Map<Destination>(new Source { Id = id, Rate = id / 2m }))));
        Assert.That(results.Select(result => (result.Id, result.Rate)),
            Is.EqualTo(Enumerable.Range(1, 24).Select(id => (id, (decimal?)(id / 2m)))));
    }

    [Test]
    public void Throwing_getter_keeps_member_and_original_exception()
    {
        var mapper = new MapperConfiguration(c => c.CreateMap<ThrowingSource, ThrowingDestination>()).CreateMapper();
        var error = Assert.Throws<AutoMapperMappingException>(() => mapper.Map<ThrowingDestination>(new ThrowingSource()));
        Assert.That(error!.Message, Does.Contain(".Id"));
        Assert.That(error.InnerException, Is.TypeOf<TargetInvocationException>());
        Assert.That(error.InnerException!.InnerException!.Message, Is.EqualTo("fixture"));
    }
}
