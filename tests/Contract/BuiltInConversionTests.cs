using AutoMapper;
using NUnit.Framework;

namespace Contract;

public class BuiltInConversionTests
{
    public enum SourceStatus { Pending = 1, Active = 2, Closed = 99 }
    public enum TargetStatus { closed = 10, ACTIVE = 20, Pending = 30 }

    public readonly record struct Money(decimal Amount)
    {
        public static implicit operator decimal(Money m) => m.Amount;
        public static explicit operator Money(double d) => new((decimal)d);
    }

    public class ScalarSource
    {
        public int Whole { get; set; }
        public int? OptionalCount { get; set; }
        public int? OptionalNull { get; set; }
        public int RequiredToOptional { get; set; }
        public SourceStatus Status { get; set; }
        public string StatusName { get; set; } = "";
        public string GuidText { get; set; } = "";
        public int NumberForString { get; set; }
        public Money Price { get; set; }
    }

    public class ScalarDestination
    {
        public long Whole { get; set; }
        public int OptionalCount { get; set; }
        public int OptionalNull { get; set; }
        public int? RequiredToOptional { get; set; }
        public TargetStatus Status { get; set; }
        public SourceStatus StatusName { get; set; }
        public Guid GuidText { get; set; }
        public string? NumberForString { get; set; }
        public decimal Price { get; set; }
    }

    public class CollectionItem { public int Id { get; set; } }
    public class CollectionItemDto { public int Id { get; set; } }

    public class CollectionHolderSource
    {
        public List<CollectionItem>? SetItems { get; set; }
        public Dictionary<string, CollectionItem>? Lookup { get; set; }
        public Dictionary<string, int>? Scores { get; set; }
    }

    public class CollectionHolderDestination
    {
        public HashSet<CollectionItemDto>? SetItems { get; set; }
        public IReadOnlyDictionary<string, CollectionItemDto>? Lookup { get; set; }
        public Dictionary<string, string>? Scores { get; set; }
    }

    [Test]
    public void Built_in_scalar_nullable_enum_string_and_operator_conversions_match_contract()
    {
        var config = new MapperConfiguration(c => c.CreateMap<ScalarSource, ScalarDestination>());
        config.AssertConfigurationIsValid();
        var mapper = config.CreateMapper();

        var expectedGuid = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var result = mapper.Map<ScalarDestination>(new ScalarSource
        {
            Whole = 42,
            OptionalCount = 7,
            OptionalNull = null,
            RequiredToOptional = 9,
            Status = SourceStatus.Active,
            StatusName = "closed",
            GuidText = expectedGuid.ToString(),
            NumberForString = 123,
            Price = new Money(19.95m)
        });

        Assert.That(result.Whole, Is.EqualTo(42L));
        Assert.That(result.OptionalCount, Is.EqualTo(7));
        Assert.That(result.OptionalNull, Is.EqualTo(0));
        Assert.That(result.RequiredToOptional, Is.EqualTo(9));
        Assert.That(result.Status, Is.EqualTo(TargetStatus.ACTIVE));
        Assert.That(result.StatusName, Is.EqualTo(SourceStatus.Closed));
        Assert.That(result.GuidText, Is.EqualTo(expectedGuid));
        Assert.That(result.NumberForString, Is.EqualTo("123"));
        Assert.That(result.Price, Is.EqualTo(19.95m));
    }

    [Test]
    public void HashSet_and_dictionary_collections_map_keys_and_values()
    {
        var config = new MapperConfiguration(c =>
        {
            c.CreateMap<CollectionItem, CollectionItemDto>();
            c.CreateMap<CollectionHolderSource, CollectionHolderDestination>();
        });
        config.AssertConfigurationIsValid();
        var mapper = config.CreateMapper();

        var dst = mapper.Map<CollectionHolderDestination>(new CollectionHolderSource
        {
            SetItems = [new() { Id = 1 }, new() { Id = 2 }],
            Lookup = new() { ["a"] = new() { Id = 10 } },
            Scores = new() { ["x"] = 99 }
        });

        Assert.That(dst.SetItems!.Select(i => i.Id).OrderBy(x => x), Is.EqualTo(new[] { 1, 2 }));
        Assert.That(dst.Lookup!["a"].Id, Is.EqualTo(10));
        Assert.That(dst.Scores!["x"], Is.EqualTo("99"));

        var empty = mapper.Map<CollectionHolderDestination>(new CollectionHolderSource());
        Assert.That(empty.SetItems, Is.Empty);
        Assert.That(empty.Lookup, Is.Empty);
        Assert.That(empty.Scores, Is.Empty);
    }
}
