using AutoMapper;
using NUnit.Framework;

namespace Contract;

public class CollectionInliningTests
{
    public sealed class Tag
    {
        public string Code { get; set; } = "";
    }

    public sealed class TagDto
    {
        public string? Code { get; set; }
    }

    public sealed class FlatItem
    {
        public int Id { get; set; }
        public int Score { get; set; }
        public string Name { get; set; } = "";
        public Tag? Tag { get; set; }
    }

    public sealed class FlatItemDto
    {
        public int Id { get; set; }
        public long Score { get; set; }
        public string? Name { get; set; }
        public string? TagCode { get; set; }
        public TagDto? Tag { get; set; }
    }

    public sealed record ItemRecord(int Id, string Label);

    public sealed record ItemRecordDto(int Id, string Label);

    public sealed class Container
    {
        public List<FlatItem> ListItems { get; set; } = [];
        public FlatItem[] ArrayItems { get; set; } = [];
        public IEnumerable<FlatItem> SeqItems { get; set; } = [];
    }

    public sealed class ContainerDto
    {
        public List<FlatItemDto> ListItems { get; set; } = [];
        public FlatItemDto[] ArrayItems { get; set; } = [];
        public List<FlatItemDto> SeqItems { get; set; } = [];
    }

    public sealed class ThrowingItem
    {
        public int Id => throw new InvalidOperationException("boom");
    }

    public sealed class ThrowingItemDto
    {
        public int Id { get; set; }
    }

    public sealed class TreeNode
    {
        public int Id { get; set; }
        public List<TreeNode> Children { get; set; } = [];
    }

    public sealed class TreeNodeDto
    {
        public int Id { get; set; }
        public List<TreeNodeDto> Children { get; set; } = [];
    }

    public class PolyBase
    {
        public string BaseName { get; set; } = "";
    }

    public sealed class PolyChild : PolyBase
    {
        public int Level { get; set; }
    }

    public class PolyBaseDto
    {
        public string? BaseName { get; set; }
    }

    public sealed class PolyChildDto : PolyBaseDto
    {
        public int Level { get; set; }
    }

    [Test]
    public void Inlined_list_and_array_mappings_handle_empty_large_null_elements_and_nested_graphs()
    {
        var config = new MapperConfiguration(c =>
        {
            c.CreateMap<Tag, TagDto>();
            c.CreateMap<FlatItem, FlatItemDto>()
                .ForMember(d => d.TagCode, o => o.MapFrom(s => s.Tag != null ? s.Tag.Code : null));
            c.CreateMap<ItemRecord, ItemRecordDto>();
            c.CreateMap<Container, ContainerDto>();
        });
        config.AssertConfigurationIsValid();

        var mapper = config.CreateMapper();

        Assert.That(mapper.Map<List<FlatItemDto>>(new List<FlatItem>()), Is.Empty);
        Assert.That(mapper.Map<FlatItemDto[]>(Array.Empty<FlatItem>()), Is.Empty);
        Assert.That(mapper.Map<List<FlatItemDto>>((List<FlatItem>?)null), Is.Empty);

        var hundred = Enumerable.Range(0, 100)
            .Select(i => i == 42
                ? null!
                : new FlatItem { Id = i, Score = i * 10, Name = $"N{i}", Tag = new Tag { Code = $"T{i}" } })
            .ToList();

        var listToList = mapper.Map<List<FlatItem>, List<FlatItemDto>>(hundred);
        var listToArr = mapper.Map<List<FlatItem>, FlatItemDto[]>(hundred);
        var arrToList = mapper.Map<FlatItem[], List<FlatItemDto>>([.. hundred]);
        var arrToArr = mapper.Map<FlatItem[], FlatItemDto[]>([.. hundred]);

        Assert.That(listToList.Count, Is.EqualTo(100));
        Assert.That(listToArr.Length, Is.EqualTo(100));
        Assert.That(arrToList.Count, Is.EqualTo(100));
        Assert.That(arrToArr.Length, Is.EqualTo(100));

        Assert.That(listToList[42], Is.Null);
        Assert.That(listToArr[42], Is.Null);
        Assert.That(arrToList[42], Is.Null);
        Assert.That(arrToArr[42], Is.Null);

        Assert.That((listToList[99].Id, listToList[99].Score, listToList[99].TagCode, listToList[99].Tag!.Code),
            Is.EqualTo((99, 990L, "T99", "T99")));
        Assert.That((listToArr[7].Id, listToArr[7].Score, listToArr[7].Tag!.Code),
            Is.EqualTo((7, 70L, "T7")));

        var recList = mapper.Map<List<ItemRecordDto>>(new List<ItemRecord> { new(1, "Alpha"), new(2, "Beta") });
        Assert.That(recList, Is.EqualTo(new[] { new ItemRecordDto(1, "Alpha"), new ItemRecordDto(2, "Beta") }));

        var containerDto = mapper.Map<ContainerDto>(new Container
        {
            ListItems = [new FlatItem { Id = 1, Name = "L" }],
            ArrayItems = [new FlatItem { Id = 2, Name = "A" }],
            SeqItems = new[] { new FlatItem { Id = 3, Name = "S" } }.Select(x => x)
        });
        Assert.That(containerDto.ListItems.Single().Name, Is.EqualTo("L"));
        Assert.That(containerDto.ArrayItems.Single().Name, Is.EqualTo("A"));
        Assert.That(containerDto.SeqItems.Single().Name, Is.EqualTo("S"));
    }

    [Test]
    public void Throwing_getter_inside_collection_element_throws_AutoMapperMappingException()
    {
        var mapper = new MapperConfiguration(c => c.CreateMap<ThrowingItem, ThrowingItemDto>()).CreateMapper();
        Assert.Throws<AutoMapperMappingException>(() => mapper.Map<List<ThrowingItemDto>>(new List<ThrowingItem> { new() }));
        Assert.Throws<AutoMapperMappingException>(() => mapper.Map<ThrowingItemDto[]>(new List<ThrowingItem> { new() }));
    }

    [Test]
    public void Self_referential_collection_maps_work_with_PreserveReferences_and_MaxDepth()
    {
        var cycleCfg = new MapperConfiguration(c =>
            c.CreateMap<TreeNode, TreeNodeDto>().PreserveReferences());
        var depthCfg = new MapperConfiguration(c =>
            c.CreateMap<TreeNode, TreeNodeDto>().MaxDepth(2));

        var root = new TreeNode { Id = 1 };
        var child = new TreeNode { Id = 2 };
        root.Children.Add(child);
        child.Children.Add(root);

        var cyclicDto = cycleCfg.CreateMapper().Map<TreeNodeDto>(root);
        Assert.That(cyclicDto.Id, Is.EqualTo(1));
        Assert.That(cyclicDto.Children[0].Children[0], Is.SameAs(cyclicDto));

        var nonCyclicTree = new TreeNode
        {
            Id = 1,
            Children = [new TreeNode { Id = 2, Children = [new TreeNode { Id = 3 }] }]
        };
        var bounded = depthCfg.CreateMapper().Map<TreeNodeDto>(nonCyclicTree);
        Assert.That(bounded.Id, Is.EqualTo(1));
        Assert.That(bounded.Children[0].Id, Is.EqualTo(2));
        Assert.That(bounded.Children[0].Children, Is.Empty);
    }

    [Test]
    public void Polymorphic_collections_keep_derived_runtime_dispatch()
    {
        var config = new MapperConfiguration(c =>
        {
            c.CreateMap<PolyBase, PolyBaseDto>()
                .Include<PolyChild, PolyChildDto>();
            c.CreateMap<PolyChild, PolyChildDto>();
        });
        config.AssertConfigurationIsValid();

        var result = config.CreateMapper().Map<List<PolyBaseDto>>(new List<PolyBase>
        {
            new() { BaseName = "Base" },
            new PolyChild { BaseName = "Child", Level = 9 }
        });

        Assert.That(result[0], Is.TypeOf<PolyBaseDto>());
        Assert.That(result[1], Is.TypeOf<PolyChildDto>());
        Assert.That(((PolyChildDto)result[1]).Level, Is.EqualTo(9));
    }
}
