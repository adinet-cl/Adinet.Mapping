using System.Buffers;
using System.Runtime.CompilerServices;
using AutoMapper;
using NUnit.Framework;

namespace Compatibility;

public class ModernExtensionsAndDiagnosticsTests
{
    public readonly record struct PointSrc(int X, int Y);
    public struct PointDst
    {
        public int X { get; set; }
        public int Y { get; set; }
    }

    public sealed class ItemSrc { public int Id { get; set; } public string Name { get; set; } = ""; }
    public sealed class ItemDst { public int Id { get; set; } public string? Name { get; set; } }

    public class Animal { public string Name { get; set; } = ""; }
    public sealed class Dog : Animal { public bool GoodBoy { get; set; } }
    public class AnimalDto { public string? Name { get; set; } }
    public sealed class DogDto : AnimalDto { public bool GoodBoy { get; set; } }

    public sealed class UnmappedDst { public int Id { get; set; } public string? MissingProp { get; set; } }
    public sealed class SourceOnlySrc { public int Id { get; set; } public string? Extra { get; set; } }
    public sealed class SourceOnlyDst { public int Id { get; set; } }
    public sealed class UnconstructibleDto { private UnconstructibleDto() { } public int Id { get; set; } }
    public sealed class IncompatibleSrc { public Guid Raw { get; set; } }
    public sealed class IncompatibleDst { public DateOnly Raw { get; set; } }

    public sealed class SelfNode { public int Id { get; set; } public SelfNode? Parent { get; set; } public List<SelfNode> Children { get; set; } = []; }
    public sealed class SelfNodeDto { public int Id { get; set; } public SelfNodeDto? Parent { get; set; } public List<SelfNodeDto> Children { get; set; } = []; }

    public sealed class Author { public string Name { get; set; } = ""; public List<Book> Books { get; set; } = []; }
    public sealed class AuthorDto { public string? Name { get; set; } public List<BookDto> Books { get; set; } = []; }
    public sealed class Book { public string Title { get; set; } = ""; public Author? Author { get; set; } }
    public sealed class BookDto { public string? Title { get; set; } public AuthorDto? Author { get; set; } }

    public sealed class PrecisionSrc
    {
        public long Big { get; set; }
        public int SafeWide { get; set; }
        public decimal Price { get; set; }
        public int? MaybeCount { get; set; }
        public string ParsedId { get; set; } = "";
    }

    public sealed class PrecisionDto
    {
        public int Big { get; set; }
        public long SafeWide { get; set; }
        public double Price { get; set; }
        public int MaybeCount { get; set; }
        public Guid ParsedId { get; set; }
    }

    public sealed class ThrowingBatchSrc
    {
        public int Id => throw new InvalidOperationException("bad item");
    }

    private sealed class MinimalCustomMapper(IMapper inner) : IMapper
    {
        public IConfigurationProvider ConfigurationProvider => inner.ConfigurationProvider;
        public TDestination Map<TDestination>(object? source) => inner.Map<TDestination>(source);
        public TDestination Map<TSource, TDestination>(TSource source) => inner.Map<TSource, TDestination>(source);
        public TDestination Map<TSource, TDestination>(TSource source, TDestination destination) => inner.Map(source, destination);
    }

    private sealed class MinimalCustomConfigProvider : IConfigurationProvider
    {
        public IMapper CreateMapper() => throw new NotImplementedException();
        public void AssertConfigurationIsValid() { }
    }

    [Test]
    public void MapSpan_handles_classes_null_elements_slices_polymorphism_and_zero_allocation_structs()
    {
        var config = new MapperConfiguration(c =>
        {
            c.CreateMap<PointSrc, PointDst>();
            c.CreateMap<ItemSrc, ItemDst>();
            c.CreateMap<Animal, AnimalDto>().Include<Dog, DogDto>();
            c.CreateMap<Dog, DogDto>();
        });
        config.CompileMappings();
        var mapper = config.CreateMapper();

        Span<PointSrc> srcStack = stackalloc PointSrc[4];
        for (var i = 0; i < srcStack.Length; i++)
            srcStack[i] = new PointSrc(i + 1, (i + 1) * 10);
        Span<PointDst> dstStack = stackalloc PointDst[4];

        Assert.That(mapper.MapSpan<PointSrc, PointDst>(ReadOnlySpan<PointSrc>.Empty, Span<PointDst>.Empty), Is.EqualTo(0));
        var written = mapper.MapSpan(srcStack, dstStack);
        Assert.That(written, Is.EqualTo(4));
        Assert.That((dstStack[3].X, dstStack[3].Y), Is.EqualTo((4, 40)));

        // Warmup + verify zero heap allocations for struct-to-struct MapSpan
        for (var i = 0; i < 500; i++)
            mapper.MapSpan(srcStack, dstStack);
        var beforeBytes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1_000; i++)
            mapper.MapSpan(srcStack, dstStack);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
        Assert.That(allocated / 1_000, Is.Zero);

        var rented = ArrayPool<ItemDst>.Shared.Rent(4);
        try
        {
            ItemSrc[] items = [new ItemSrc { Id = 1, Name = "A" }, null!, new ItemSrc { Id = 3, Name = "C" }];
            var count = mapper.MapSpan<ItemSrc, ItemDst>(items.AsSpan(), rented.AsSpan());
            Assert.That(count, Is.EqualTo(3));
            Assert.That(rented[0].Name, Is.EqualTo("A"));
            Assert.That(rented[1], Is.Null);
            Assert.That(rented[2].Id, Is.EqualTo(3));
        }
        finally
        {
            ArrayPool<ItemDst>.Shared.Return(rented, clearArray: true);
        }

        Animal[] animals = [new Animal { Name = "Cat" }, new Dog { Name = "Rex", GoodBoy = true }];
        var animalDtos = new AnimalDto[2];
        mapper.MapSpan<Animal, AnimalDto>(animals, animalDtos);
        Assert.That(animalDtos[0], Is.TypeOf<AnimalDto>());
        Assert.That(animalDtos[1], Is.TypeOf<DogDto>());
        Assert.That(((DogDto)animalDtos[1]).GoodBoy, Is.True);

        var customWritten = new MinimalCustomMapper(mapper).MapSpan(srcStack, dstStack);
        Assert.That(customWritten, Is.EqualTo(4));

        Assert.Throws<ArgumentException>(() =>
        {
            Span<PointSrc> s = [new PointSrc(1, 2), new PointSrc(3, 4)];
            Span<PointDst> d = new PointDst[1];
            mapper.MapSpan(s, d);
        });
        Assert.Throws<ArgumentNullException>(() =>
        {
            IMapper? nullMapper = null;
            nullMapper!.MapSpan(ReadOnlySpan<PointSrc>.Empty, Span<PointDst>.Empty);
        });
    }

    [Test]
    public async Task MapStream_yields_lazily_and_honors_cancellation()
    {
        var config = new MapperConfiguration(c =>
        {
            c.CreateMap<ItemSrc, ItemDst>();
            c.CreateMap<Animal, AnimalDto>().Include<Dog, DogDto>();
            c.CreateMap<Dog, DogDto>();
        });
        var mapper = config.CreateMapper();

        Assert.Throws<ArgumentNullException>(() => mapper.MapStream<ItemSrc, ItemDst>(null!));

        var generatedCount = 0;
        async IAsyncEnumerable<ItemSrc> Produce([EnumeratorCancellation] CancellationToken ct = default)
        {
            for (var i = 1; i <= 3; i++)
            {
                ct.ThrowIfCancellationRequested();
                generatedCount++;
                await Task.Yield();
                yield return i == 2 ? null! : new ItemSrc { Id = i, Name = $"S{i}" };
            }
        }

        await using var enumerator = mapper.MapStream<ItemSrc, ItemDst>(Produce()).GetAsyncEnumerator();
        Assert.That(await enumerator.MoveNextAsync(), Is.True);
        Assert.That(generatedCount, Is.EqualTo(1));
        Assert.That(enumerator.Current.Id, Is.EqualTo(1));

        Assert.That(await enumerator.MoveNextAsync(), Is.True);
        Assert.That(generatedCount, Is.EqualTo(2));
        Assert.That(enumerator.Current, Is.Null);

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in mapper.MapStream<ItemSrc, ItemDst>(Produce(CancellationToken.None), cts.Token))
            {
            }
        });

        async IAsyncEnumerable<Animal> ProduceAnimals()
        {
            await Task.Yield();
            yield return new Dog { Name = "Bolt", GoodBoy = true };
        }

        var polyResults = new List<AnimalDto>();
        await foreach (var dto in mapper.MapStream<Animal, AnimalDto>(ProduceAnimals()))
            polyResults.Add(dto);
        Assert.That(polyResults.Single(), Is.TypeOf<DogDto>());
    }

    [Test]
    public void TryMap_returns_false_with_exception_instead_of_throwing()
    {
        var mapper = new MapperConfiguration(c =>
        {
            c.CreateMap<ItemSrc, ItemDst>();
            c.CreateMap<ThrowingBatchSrc, ItemDst>();
        }).CreateMapper();

        Assert.That(mapper.TryMap<ItemSrc, ItemDst>(new ItemSrc { Id = 10, Name = "Ok" }, out var ok, out var okErr), Is.True);
        Assert.That(ok.Id, Is.EqualTo(10));
        Assert.That(okErr, Is.Null);

        Assert.That(mapper.TryMap<ItemDst>((object)new ItemSrc { Id = 11, Name = "Untyped" }, out var untypedOk, out var untypedErr), Is.True);
        Assert.That(untypedOk.Name, Is.EqualTo("Untyped"));
        Assert.That(untypedErr, Is.Null);

        Assert.That(mapper.TryMap<PointSrc, PointDst>(new PointSrc(1, 2), out var missingRes, out var missingErr), Is.False);
        Assert.That(missingRes, Is.EqualTo(default(PointDst)));
        Assert.That(missingErr, Is.TypeOf<AutoMapperMappingException>());

        Assert.That(mapper.TryMap<ThrowingBatchSrc, ItemDst>(new ThrowingBatchSrc(), out _, out var throwErr), Is.False);
        Assert.That(throwErr, Is.TypeOf<AutoMapperMappingException>());
    }

    [Test]
    public void AnalyzeConfiguration_reports_errors_unguarded_cycles_narrowing_and_info_cleanly()
    {
        var cleanCfg = new MapperConfiguration(c => c.CreateMap<ItemSrc, ItemDst>());
        var cleanReport = cleanCfg.AnalyzeConfiguration();
        Assert.That(cleanReport.HasErrors, Is.False);
        Assert.That(cleanReport.HasWarnings, Is.False);
        Assert.That(cleanReport.Diagnostics, Is.Empty);
        cleanReport.ThrowIfWarningsOrErrors();

        var errorCfg = new MapperConfiguration(c =>
        {
            c.CreateMap<ItemSrc, UnmappedDst>();
            c.CreateMap<SourceOnlySrc, SourceOnlyDst>(MemberList.Source);
            c.CreateMap<ItemSrc, UnconstructibleDto>();
            c.CreateMap<IncompatibleSrc, IncompatibleDst>();
        });
        var errorReport = errorCfg.AnalyzeConfiguration();
        Assert.That(errorReport.HasErrors, Is.True);
        Assert.That(errorReport.Errors.Select(e => e.Code), Is.EquivalentTo(new[]
        {
            MappingDiagnosticCode.UnmappedDestinationMember,
            MappingDiagnosticCode.UnmappedSourceMember,
            MappingDiagnosticCode.MissingConstructor,
            MappingDiagnosticCode.IncompatibleMemberConversion
        }));
        Assert.Throws<AutoMapperConfigurationException>(errorReport.ThrowIfErrors);

        // Self-cycle and mutual cycle without protection
        var unguardedCycles = new MapperConfiguration(c =>
        {
            c.CreateMap<SelfNode, SelfNodeDto>();
            c.CreateMap<Author, AuthorDto>();
            c.CreateMap<Book, BookDto>();
        }).AnalyzeConfiguration();
        Assert.That(unguardedCycles.Warnings.Count(w => w.Code == MappingDiagnosticCode.UnguardedReferenceCycle), Is.EqualTo(2));
        Assert.Throws<AutoMapperConfigurationException>(unguardedCycles.ThrowIfWarningsOrErrors);

        // Adding PreserveReferences or MaxDepth clears cycle warnings
        var guardedByRefs = new MapperConfiguration(c =>
        {
            c.CreateMap<SelfNode, SelfNodeDto>().PreserveReferences();
            c.CreateMap<Author, AuthorDto>().PreserveReferences();
            c.CreateMap<Book, BookDto>();
        }).AnalyzeConfiguration();
        Assert.That(guardedByRefs.Warnings.Where(w => w.Code == MappingDiagnosticCode.UnguardedReferenceCycle), Is.Empty);

        var guardedByDepth = new MapperConfiguration(c =>
            c.CreateMap<SelfNode, SelfNodeDto>().MaxDepth(2)).AnalyzeConfiguration();
        Assert.That(guardedByDepth.Warnings.Where(w => w.Code == MappingDiagnosticCode.UnguardedReferenceCycle), Is.Empty);

        // Narrowing, nullable-to-value Info, and runtime string parsing Info
        var precisionReport = new MapperConfiguration(c => c.CreateMap<PrecisionSrc, PrecisionDto>()).AnalyzeConfiguration();
        Assert.That(precisionReport.HasErrors, Is.False);
        Assert.That(precisionReport.Warnings.Where(w => w.Code == MappingDiagnosticCode.NarrowingConversion).Select(w => w.MemberName),
            Is.EquivalentTo(new[] { nameof(PrecisionDto.Big), nameof(PrecisionDto.Price) }));
        Assert.That(precisionReport.Diagnostics.Any(d =>
            d.Code == MappingDiagnosticCode.NullableToNonNullableValue &&
            d.Severity == MappingDiagnosticSeverity.Info &&
            d.MemberName == nameof(PrecisionDto.MaybeCount)), Is.True);
        Assert.That(precisionReport.Diagnostics.Any(d =>
            d.Code == MappingDiagnosticCode.RuntimeStringParsing &&
            d.Severity == MappingDiagnosticSeverity.Info &&
            d.MemberName == nameof(PrecisionDto.ParsedId)), Is.True);

        // Info-only does not fail ThrowIfWarningsOrErrors, NullSubstitute clears NullableToNonNullableValue
        var infoOnlyCfg = new MapperConfiguration(c => c.CreateMap<PrecisionSrc, PrecisionDto>()
            .ForMember(d => d.Big, o => o.MapFrom(s => 1))
            .ForMember(d => d.Price, o => o.MapFrom(s => 1.0))
            .ForMember(d => d.MaybeCount, o => o.NullSubstitute(0)));
        var infoOnlyReport = infoOnlyCfg.AnalyzeConfiguration();
        Assert.That(infoOnlyReport.HasWarnings, Is.False);
        Assert.That(infoOnlyReport.Diagnostics.Any(d => d.Code == MappingDiagnosticCode.RuntimeStringParsing), Is.True);
        Assert.That(infoOnlyReport.Diagnostics.Any(d => d.Code == MappingDiagnosticCode.NullableToNonNullableValue), Is.False);
        infoOnlyReport.ThrowIfWarningsOrErrors();

        var explanation = guardedByRefs.ToString();
        Assert.That(explanation, Does.Contain("No mapping diagnostics."));
    }

    [Test]
    public void ExplainAllMaps_lists_sorted_maps_with_flags_and_custom_provider_defaults_throw()
    {
        var config = new MapperConfiguration(c =>
        {
            c.CreateMap<SelfNode, SelfNodeDto>().MaxDepth(3).PreserveReferences();
            c.CreateMap<ItemSrc, ItemDst>();
        });

        var all = config.ExplainAllMaps();
        var idxItem = all.IndexOf("=== ItemSrc -> ItemDst ===", StringComparison.Ordinal);
        var idxSelf = all.IndexOf("=== SelfNode -> SelfNodeDto === [PreserveReferences, MaxDepth=3]", StringComparison.Ordinal);
        Assert.That(idxItem, Is.GreaterThanOrEqualTo(0));
        Assert.That(idxSelf, Is.GreaterThan(idxItem));
        Assert.That(all, Does.Contain("Name <- Name"));

        IConfigurationProvider minimal = new MinimalCustomConfigProvider();
        Assert.Throws<NotSupportedException>(() => minimal.AnalyzeConfiguration());
        Assert.Throws<NotSupportedException>(() => minimal.ExplainAllMaps());
    }
}
