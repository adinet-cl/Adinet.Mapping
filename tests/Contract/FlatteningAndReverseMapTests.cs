using AutoMapper;
using AutoMapper.Configuration;
using NUnit.Framework;

namespace Contract;

public class FlatteningAndReverseMapTests
{
    public class Location
    {
        public string? City { get; set; }
        public string? Country { get; set; }
    }

    public class Account
    {
        public int Id { get; set; }
        public string FullName { get; set; } = "";
        public Location? PrimaryLocation { get; set; }
        public decimal GetBalance() => 42.5m;
    }

    public class AccountSummary
    {
        public int Id { get; set; }
        public string? DisplayName { get; set; }
        public string? PrimaryLocationCity { get; set; }
        public decimal Balance { get; set; }
    }

    public class AccountFlatCity
    {
        public int Id { get; set; }
        public string? City { get; set; }
    }

    public class PatchTarget
    {
        public Location? PrimaryLocation { get; set; }
    }

    [Test]
    public void Convention_flattening_and_GetMethod_mapping_handle_null_intermediate_paths()
    {
        var config = new MapperConfiguration(c =>
            c.CreateMap<Account, AccountSummary>()
                .ForMember(d => d.DisplayName, o => o.MapFrom(s => s.FullName)));
        config.AssertConfigurationIsValid();
        var mapper = config.CreateMapper();

        var mapped = mapper.Map<AccountSummary>(new Account
        {
            Id = 5,
            FullName = "Ada",
            PrimaryLocation = new Location { City = "Lima" }
        });
        Assert.That((mapped.Id, mapped.DisplayName, mapped.PrimaryLocationCity, mapped.Balance),
            Is.EqualTo((5, "Ada", "Lima", 42.5m)));

        var withNull = mapper.Map<AccountSummary>(new Account { Id = 6, FullName = "Bob", PrimaryLocation = null });
        Assert.That(withNull.PrimaryLocationCity, Is.Null);
    }

    [Test]
    public void ReverseMap_reverses_ForMember_and_unflattens_nested_paths()
    {
        var config = new MapperConfiguration(c =>
        {
            c.CreateMap<Account, AccountFlatCity>()
                .ForMember(d => d.City, o => o.MapFrom(s => s.PrimaryLocation!.City))
                .ReverseMap()
                .ForMember(s => s.FullName, o => o.Ignore());
        });
        config.AssertConfigurationIsValid();
        var mapper = config.CreateMapper();

        var dto = mapper.Map<AccountFlatCity>(new Account
        {
            Id = 11,
            PrimaryLocation = new Location { City = "Santiago" }
        });
        Assert.That((dto.Id, dto.City), Is.EqualTo((11, "Santiago")));

        var roundTripped = mapper.Map<Account>(dto);
        Assert.That(roundTripped.Id, Is.EqualTo(11));
        Assert.That(roundTripped.PrimaryLocation?.City, Is.EqualTo("Santiago"));
    }

    [Test]
    public void ForPath_materializes_intermediate_objects_and_honors_condition()
    {
        var config = new MapperConfiguration(c =>
            c.CreateMap<AccountFlatCity, PatchTarget>()
                .ForPath(d => d.PrimaryLocation!.City, o =>
                {
                    o.MapFrom(s => s.City);
                    o.Condition(ctx => ctx.SourceMember is not null);
                }));
        config.AssertConfigurationIsValid();
        var mapper = config.CreateMapper();

        var created = mapper.Map<PatchTarget>(new AccountFlatCity { City = "Valdivia" });
        Assert.That(created.PrimaryLocation?.City, Is.EqualTo("Valdivia"));

        var skipped = mapper.Map(new AccountFlatCity { City = null }, new PatchTarget { PrimaryLocation = new Location { City = "keep" } });
        Assert.That(skipped.PrimaryLocation?.City, Is.EqualTo("keep"));
    }
}
