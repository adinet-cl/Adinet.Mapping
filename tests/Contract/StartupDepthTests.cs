using AutoMapper;
using AutoMapper.Internal;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Contract;

public class StartupDepthTests
{
    [Test]
    public void Startup_scans_profiles_and_limits_recursive_pairs_to_sixty_four()
    {
        var services = new ServiceCollection();
        services.AddAutoMapper(cfg =>
        {
            cfg.AddMaps(typeof(StartupDepthTests).Assembly);
            ((IProfileExpressionInternal)cfg).ForAllMaps((typeMap, mappingExpression) =>
            {
                if (typeMap.MaxDepth == 0) mappingExpression.MaxDepth(64);
            });
        });
        using var provider = services.BuildServiceProvider();
        var mapper = provider.GetRequiredService<IMapper>();
        var result = mapper.Map<DepthNodeDto>(Chain(65));

        for (var i = 1; i <= 64; i++)
        {
            Assert.That(result, Is.Not.Null, $"Node {i}");
            Assert.That(result!.Value, Is.EqualTo(i));
            result = result.Next;
        }
        Assert.That(result, Is.Null);
        Assert.That(mapper.Map<DepthNodeDto>(new DepthNode { Value = 7 }).Value, Is.EqualTo(7));
    }

    [Test]
    public void Global_rule_keeps_a_depth_already_set_on_a_map()
    {
        var configuration = new MapperConfiguration(cfg =>
        {
            ((IProfileExpressionInternal)cfg).ForAllMaps((typeMap, mappingExpression) =>
            {
                if (typeMap.MaxDepth == 0) mappingExpression.MaxDepth(64);
            });
            cfg.CreateMap<DepthNode, DepthNodeDto>().MaxDepth(2);
        });
        var mapper = configuration.CreateMapper();
        var source = new DepthNode
        {
            Children = [new() { Next = new(), Children = [new()] }, new() { Value = 9 }]
        };
        var result = mapper.Map<DepthNodeDto>(source);
        Assert.That(result.Children, Has.Count.EqualTo(2));
        Assert.That(result.Children[0].Next, Is.Null);
        Assert.That(result.Children[0].Children, Is.Empty);
        Assert.That(result.Children[1].Value, Is.EqualTo(9));
    }

    [Test]
    public void Global_depth_rules_do_not_change_a_reused_profile()
    {
        var profile = new DepthProfile();
        var limited = new MapperConfiguration(cfg =>
        {
            cfg.AddProfile(profile);
            ((IProfileExpressionInternal)cfg).ForAllMaps((_, map) => map.MaxDepth(1));
        }).CreateMapper();
        var unrestricted = new MapperConfiguration(cfg => cfg.AddProfile(profile)).CreateMapper();
        Assert.That(limited.Map<DepthNodeDto>(Chain(2)).Next, Is.Null);
        Assert.That(unrestricted.Map<DepthNodeDto>(Chain(2)).Next?.Value, Is.EqualTo(2));
    }

    [Test]
    public void Explicit_list_map_runs_before_the_builtin_collection_depth_cutoff()
    {
        var explicitInvocations = 0;
        var mapper = new MapperConfiguration(cfg =>
        {
            cfg.CreateMap<DepthCollection, DepthNodeDto>()
                .ForMember(d => d.Next, o => o.Ignore())
                .MaxDepth(1);
            cfg.CreateMap<IEnumerable<DepthNode>, List<DepthNodeDto>>()
                .AfterMap((_, list, _) =>
                {
                    explicitInvocations++;
                    list.Add(new DepthNodeDto { Value = 71 });
                });
        }).CreateMapper();
        var output = mapper.Map<DepthNodeDto>(new DepthCollection { Children = new List<DepthNode> { new() { Value = 42 } } });
        Assert.That(explicitInvocations, Is.EqualTo(1));
        Assert.That(output.Children.Select(child => child.Value), Is.EqualTo(new[] { 71 }));
    }

    public class DepthCollection
    {
        public int Value { get; set; }
        public IEnumerable<DepthNode> Children { get; set; } = [];
    }

#if ADINET_MAPPING_TESTS
    [Test]
    public void No_configured_depth_keeps_the_existing_recursion_guard()
    {
        var mapper = new MapperConfiguration(cfg => cfg.CreateMap<DepthNode, DepthNodeDto>()).CreateMapper();
        Assert.Throws<AutoMapperMappingException>(() => mapper.Map<DepthNodeDto>(Chain(66)));
    }
#endif

    private static DepthNode Chain(int length)
    {
        DepthNode? next = null;
        for (var i = length; i > 0; i--) next = new() { Next = next, Value = i };
        return next!;
    }
}

public class DepthNode
{
    public int Value { get; set; }
    public DepthNode? Next { get; set; }
    public List<DepthNode> Children { get; set; } = [];
}

public class DepthNodeDto
{
    public int Value { get; set; }
    public DepthNodeDto? Next { get; set; }
    public List<DepthNodeDto> Children { get; set; } = [];
}

public class DepthProfile : Profile
{
    public DepthProfile() => CreateMap<DepthNode, DepthNodeDto>();
}
