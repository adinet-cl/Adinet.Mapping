using AutoMapper;
using NUnit.Framework;

namespace Adinet.Mapping.Verification;

public sealed class OrderMappingTests
{
    private static MapperConfiguration Configure() => new(cfg => cfg.AddProfile<OrderProfile>());

    [Test]
    public void New_summary_maps_the_id_and_computes_the_total()
    {
        var configuration = Configure();
        configuration.AssertConfigurationIsValid();
        var summary = configuration.CreateMapper().Map<OrderSummary>(new Order(42, 3, 12.50m));

        Assert.That(summary.Id, Is.EqualTo(42));
        Assert.That(summary.Total, Is.EqualTo(37.50m));
    }

    [Test]
    public void Updating_an_existing_summary_replaces_mapped_values_and_preserves_the_note()
    {
        var summary = new OrderSummary { Id = 1, Total = -1m, Note = "Keep this note" };
        var result = Configure().CreateMapper().Map(new Order(7, 2, 4.25m), summary);

        Assert.That(result, Is.SameAs(summary));
        Assert.That(summary.Id, Is.EqualTo(7));
        Assert.That(summary.Total, Is.EqualTo(8.50m));
        Assert.That(summary.Note, Is.EqualTo("Keep this note"));
    }

    [Test]
    public void Validation_identifies_the_unmapped_property_before_mapping()
    {
        var incomplete = new MapperConfiguration(cfg => cfg.CreateMap<Order, OrderSummary>());
        var error = Assert.Throws<AutoMapperConfigurationException>(incomplete.AssertConfigurationIsValid);
        Assert.That(error!.Message, Does.Contain(nameof(OrderSummary.Total)));
    }
}

public sealed record Order(int Id, int Quantity, decimal UnitPrice);

public sealed class OrderSummary
{
    public int Id { get; set; }
    public decimal Total { get; set; }
    public string? Note { get; set; }
}

public sealed class OrderProfile : Profile
{
    public OrderProfile() => CreateMap<Order, OrderSummary>()
        .ForMember(d => d.Total, o => o.MapFrom(s => s.Quantity * s.UnitPrice))
        .ForMember(d => d.Note, o => o.Ignore());
}
