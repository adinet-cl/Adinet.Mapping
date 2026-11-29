using AutoMapper;
using NUnit.Framework;

namespace Contract;

public class ContextTests
{
    public record Entry(int Id);
    public class View { public string? Text { get; set; } }

#if ADINET_MAPPING_TESTS
    [Test]
    public void Typed_map_accepts_both_a_null_destination_and_an_options_lambda()
    {
        var mapper = new MapperConfiguration(c => c.CreateMap<Person, PersonDto>()).CreateMapper();
        var person = new Person { Id = 42 };
        Assert.That(mapper.Map<Person, PersonDto>(person, null!).Id, Is.EqualTo(42));
        Assert.That(mapper.Map<Person, PersonDto>(person, o => o.Items["label"] = "ok").Id, Is.EqualTo(42));
    }

#endif
    [Test]
    public async Task Parallel_maps_keep_separate_items_through_collection_elements()
    {
        using var rendezvous = new Barrier(2);
        var mapper = new MapperConfiguration(c => c.CreateMap<Entry, View>()
            .ForMember(d => d.Text, o => o.MapFrom((s, d, old, ctx) =>
                $"{ctx.Items["prefix"]}:{s.Id}"))).CreateMapper();

        Task<string?> Run(string prefix) => Task.Factory.StartNew(() =>
            mapper.Map<View[]>(new[] { new Entry(7) }, options =>
            {
                options.Items["prefix"] = prefix;
                if (!rendezvous.SignalAndWait(TimeSpan.FromSeconds(10))) throw new TimeoutException();
            })[0].Text, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

        Assert.That(await Task.WhenAll(Run("first"), Run("second")), Is.EqualTo(new[] { "first:7", "second:7" }));
    }

    [Test]
    public void Item_returned_as_object_is_checked_using_its_runtime_type()
    {
        var configuration = new MapperConfiguration(c => c.CreateMap<Entry, View>()
            .ForMember(d => d.Text, o => o.MapFrom((s, d, old, ctx) => ctx.Items["text"])));
        configuration.AssertConfigurationIsValid();
        var mapped = configuration.CreateMapper().Map<View>(new Entry(1), opt => opt.Items["text"] = "ok");
        Assert.That(mapped.Text, Is.EqualTo("ok"));
    }

    [Test]
    public void Resolver_receives_existing_destination_member_and_operation_items()
    {
        var mapper = new MapperConfiguration(c => c.CreateMap<Entry, View>()
            .ForMember(d => d.Text, o => o.MapFrom((s, d, old, ctx) =>
                $"{old}:{d.Text}:{ctx.Items["label"]}"))).CreateMapper();
        var target = new View { Text = "old" };
        var result = mapper.Map(new Entry(1), target, options => options.Items["label"] = "new");
        Assert.That(result, Is.SameAs(target));
        Assert.That(result.Text, Is.EqualTo("old:old:new"));
    }
}
