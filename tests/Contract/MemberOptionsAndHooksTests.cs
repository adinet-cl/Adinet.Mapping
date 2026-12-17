using System.Reflection;
using AutoMapper;
using NUnit.Framework;

namespace Contract;

public class MemberOptionsAndHooksTests
{
    public class SourceItem
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? OptionalText { get; set; }
        public List<int>? Numbers { get; set; }
        public int SkipMe { get; set; }
    }

    public class DestItem
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? OptionalText { get; set; }
        public List<int>? Numbers { get; set; }
        public string? IgnorePrefixNote { get; set; }
        public string? CustomResolved { get; set; }
        public string? MemberResolved { get; set; }
        public int? ConvertedLength { get; set; }
        internal List<string> OrderLog { get; } = [];
    }

    public class PreCondSource
    {
        public int Id { get; set; }
        public string ThrowingProp => throw new InvalidOperationException("Should not be evaluated!");
    }

    public class PreCondDest
    {
        public int Id { get; set; }
        public string? ThrowingProp { get; set; }
    }

    public sealed class CustomValueResolver : IValueResolver<SourceItem, DestItem, string?>
    {
        public string? Resolve(SourceItem source, DestItem destination, string? destMember, ResolutionContext context) =>
            $"{source.Id}:{source.Name}";
    }

    public sealed class CustomMemberResolver : IMemberValueResolver<SourceItem, DestItem, string?, string?>
    {
        public string? Resolve(SourceItem source, DestItem destination, string? sourceMember, string? destMember, ResolutionContext context) =>
            sourceMember?.ToUpperInvariant();
    }

    public sealed class StringLengthConverter : IValueConverter<string?, int?>
    {
        public int? Convert(string? sourceMember, ResolutionContext context) => sourceMember?.Length;
    }

    public sealed class AppendTagAction : IMappingAction<SourceItem, DestItem>
    {
        public void Process(SourceItem source, DestItem destination, ResolutionContext context) =>
            destination.OrderLog.Add("after-action");
    }

    public sealed class CustomPairSrc { public int X { get; set; } public int Y { get; set; } }
    public sealed class CustomPairDst { public int Sum { get; set; } }
    public sealed class SumTypeConverter : ITypeConverter<CustomPairSrc, CustomPairDst>
    {
        public CustomPairDst Convert(CustomPairSrc source, CustomPairDst destination, ResolutionContext context) =>
            new() { Sum = source.X + source.Y };
    }

    [Test]
    public void PreCondition_Condition_NullSubstitute_SetMappingOrder_Resolvers_and_Hooks_work()
    {
        var config = new MapperConfiguration(c =>
        {
            c.AddGlobalIgnore("IgnorePrefix");
            c.CreateMap<SourceItem, DestItem>()
                .BeforeMap((s, d) => d.OrderLog.Add("before"))
                .AfterMap((s, d) => d.OrderLog.Add("after"))
                .AfterMap<AppendTagAction>()
                .ForMember("Name", o =>
                {
                    o.SetMappingOrder(2);
                    o.Condition((s, d, srcMember) => srcMember is not null);
                })
                .ForMember(d => d.OptionalText, o =>
                {
                    o.NullSubstitute("N/A");
                    o.SetMappingOrder(1);
                })
                .ForMember(d => d.CustomResolved, o => o.MapFrom<CustomValueResolver>())
                .ForMember(d => d.MemberResolved, o => o.MapFrom<CustomMemberResolver, string?>(s => s.Name))
                .ForMember(d => d.ConvertedLength, o => o.ConvertUsing<StringLengthConverter, string?>(s => s.Name));
            c.CreateMap<PreCondSource, PreCondDest>()
                .ForMember(d => d.ThrowingProp, o => o.PreCondition(s => s.Id > 0));
        });
        config.AssertConfigurationIsValid();
        var mapper = config.CreateMapper();

        var existing = new DestItem { Name = "keep-me" };
        var mapped = mapper.Map(
            new SourceItem { Id = 0, Name = null, OptionalText = null },
            existing,
            opts =>
            {
                opts.BeforeMap((_, d) => d.OrderLog.Add("call-before"));
                opts.AfterMap((_, d) => d.OrderLog.Add("call-after"));
            });

        Assert.That(mapped.Name, Is.EqualTo("keep-me"));
        Assert.That(mapped.OptionalText, Is.EqualTo("N/A"));
        Assert.That(mapped.CustomResolved, Is.EqualTo("0:"));
        Assert.That(mapped.OrderLog, Is.EqualTo(new[] { "call-before", "before", "after", "after-action", "call-after" }));

        var preCondSkipped = mapper.Map<PreCondDest>(new PreCondSource { Id = 0 });
        Assert.That(preCondSkipped.ThrowingProp, Is.Null);

        var mapped2 = mapper.Map<DestItem>(new SourceItem { Id = 5, Name = "ada", OptionalText = "hello" });
        Assert.That(mapped2.MemberResolved, Is.EqualTo("ADA"));
        Assert.That(mapped2.ConvertedLength, Is.EqualTo(3));
        Assert.That(mapped2.OptionalText, Is.EqualTo("hello"));
    }

    [Test]
    public void TypeConverter_MemberList_AllowNullCollections_and_ForAllMembers_behave_as_expected()
    {
        var convConfig = new MapperConfiguration(c =>
            c.CreateMap<CustomPairSrc, CustomPairDst>().ConvertUsing<SumTypeConverter>());
        convConfig.AssertConfigurationIsValid();
        Assert.That(convConfig.CreateMapper().Map<CustomPairDst>(new CustomPairSrc { X = 3, Y = 4 }).Sum, Is.EqualTo(7));

        var patchConfig = new MapperConfiguration(c =>
        {
            c.AllowNullCollections = true;
            c.CreateMap<SourceItem, DestItem>(MemberList.None)
                .ForAllMembers(o => o.Condition((src, dst, srcVal) => srcVal is not null));
        });
        patchConfig.AssertConfigurationIsValid();
        var patchMapper = patchConfig.CreateMapper();

        var target = new DestItem { Id = 99, Name = "existing" };
        patchMapper.Map(new SourceItem { Id = 10, Name = null, Numbers = null }, target);
        Assert.That(target.Id, Is.EqualTo(10));
        Assert.That(target.Name, Is.EqualTo("existing"));
        Assert.That(target.Numbers, Is.Null);
    }

    public sealed class SourceCheckSrc { public int A { get; set; } public int IgnoredSrc { get; set; } }
    public sealed class SourceCheckDst { public int A { get; set; } }

    [Test]
    public void MemberList_Source_validates_source_members_with_ForSourceMember()
    {
        var invalid = new MapperConfiguration(c => c.CreateMap<SourceCheckSrc, SourceCheckDst>(MemberList.Source));
        Assert.Throws<AutoMapperConfigurationException>(invalid.AssertConfigurationIsValid);

        var valid = new MapperConfiguration(c =>
            c.CreateMap<SourceCheckSrc, SourceCheckDst>(MemberList.Source)
                .ForSourceMember(s => s.IgnoredSrc, o => o.DoNotValidate()));
        valid.AssertConfigurationIsValid();
    }
}
