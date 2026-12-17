using AutoMapper;
using NUnit.Framework;

namespace Contract;

public class RecordAndCtorTests
{
    public class SourceOrder
    {
        public int Id { get; set; }
        public string CustomerName { get; set; } = "";
        public decimal TotalAmount { get; set; }
        public SourceCustomer? Customer { get; set; }
    }

    public class SourceCustomer
    {
        public string Email { get; set; } = "";
    }

    public record OrderRecord(int Id, string CustomerName, string CustomerEmail, string Tag = "default")
    {
        public decimal TotalAmount { get; set; }
    }

    public sealed class ImmutableOrder
    {
        public ImmutableOrder(int id, string label)
        {
            Id = id;
            Label = label;
        }

        public int Id { get; }
        public string Label { get; }
    }

    public sealed class CustomBuilt
    {
        public CustomBuilt(string combined) => Combined = combined;
        public string Combined { get; }
    }

    [Test]
    public void Positional_record_maps_constructor_params_flattening_defaults_and_properties()
    {
        var config = new MapperConfiguration(c => c.CreateMap<SourceOrder, OrderRecord>());
        config.AssertConfigurationIsValid();
        var mapper = config.CreateMapper();

        var result = mapper.Map<OrderRecord>(new SourceOrder
        {
            Id = 10,
            CustomerName = "Ada",
            TotalAmount = 99.5m,
            Customer = new SourceCustomer { Email = "ada@example.test" }
        });

        Assert.That(result.Id, Is.EqualTo(10));
        Assert.That(result.CustomerName, Is.EqualTo("Ada"));
        Assert.That(result.CustomerEmail, Is.EqualTo("ada@example.test"));
        Assert.That(result.Tag, Is.EqualTo("default"));
        Assert.That(result.TotalAmount, Is.EqualTo(99.5m));
    }

    [Test]
    public void ForCtorParam_maps_custom_constructor_parameters_and_DisableCtorValidation_allows_unmatched()
    {
        var config = new MapperConfiguration(c =>
            c.CreateMap<SourceOrder, ImmutableOrder>()
                .ForCtorParam("label", o => o.MapFrom(s => s.CustomerName.ToUpperInvariant())));
        config.AssertConfigurationIsValid();

        var result = config.CreateMapper().Map<ImmutableOrder>(new SourceOrder
        {
            Id = 7,
            CustomerName = "grace"
        });

        Assert.That(result.Id, Is.EqualTo(7));
        Assert.That(result.Label, Is.EqualTo("GRACE"));

        var ctxConfig = new MapperConfiguration(c =>
            c.CreateMap<SourceOrder, ImmutableOrder>()
                .ForCtorParam("label", o => o.MapFrom((s, ctx) => $"{s.CustomerName}:{(string)ctx.Items["env"]}")));
        ctxConfig.AssertConfigurationIsValid();

        var ctxResult = ctxConfig.CreateMapper().Map<ImmutableOrder>(
            new SourceOrder { Id = 8, CustomerName = "linus" },
            opts => opts.Items["env"] = "prod");
        Assert.That(ctxResult.Label, Is.EqualTo("linus:prod"));
    }

    [Test]
    public void ConstructUsing_builds_destination_with_expression_and_context_overloads()
    {
        var exprConfig = new MapperConfiguration(c =>
            c.CreateMap<SourceOrder, CustomBuilt>()
                .ConstructUsing(s => new CustomBuilt($"{s.Id}-{s.CustomerName}")));
        exprConfig.AssertConfigurationIsValid();
        Assert.That(exprConfig.CreateMapper().Map<CustomBuilt>(new SourceOrder { Id = 3, CustomerName = "Ada" }).Combined,
            Is.EqualTo("3-Ada"));

        var ctxConfig = new MapperConfiguration(c =>
            c.CreateMap<SourceOrder, CustomBuilt>()
                .ConstructUsing((s, ctx) => new CustomBuilt($"{s.Id}:{(string)ctx.Items["tag"]}")));
        ctxConfig.AssertConfigurationIsValid();
        var built = ctxConfig.CreateMapper().Map<CustomBuilt>(
            new SourceOrder { Id = 4 },
            opts => opts.Items["tag"] = "ok");
        Assert.That(built.Combined, Is.EqualTo("4:ok"));
    }
}
