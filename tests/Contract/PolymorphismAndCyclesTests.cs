using AutoMapper;
using NUnit.Framework;

namespace Contract;

public class PolymorphismAndCyclesTests
{
    public class Vehicle
    {
        public string Brand { get; set; } = "";
    }

    public class Car : Vehicle
    {
        public int Doors { get; set; }
    }

    public class Truck : Vehicle
    {
        public int Axles { get; set; }
    }

    public class VehicleDto
    {
        public string? BrandName { get; set; }
    }

    public class CarDto : VehicleDto
    {
        public int Doors { get; set; }
    }

    public class TruckDto : VehicleDto
    {
        public int Axles { get; set; }
    }

    public class Fleet
    {
        public Vehicle? Flagship { get; set; }
        public List<Vehicle> Units { get; set; } = [];
    }

    public class FleetDto
    {
        public VehicleDto? Flagship { get; set; }
        public List<VehicleDto> Units { get; set; } = [];
    }

    public class GraphNode
    {
        public string Name { get; set; } = "";
        public GraphNode? Peer { get; set; }
    }

    public class GraphNodeDto
    {
        public string Name { get; set; } = "";
        public GraphNodeDto? Peer { get; set; }
    }

    public class ParentItem
    {
        public int Id { get; set; }
        public ChildItem? Child { get; set; }
    }

    public class ChildItem
    {
        public int Code { get; set; }
    }

    public class ParentItemDto
    {
        public int Id { get; set; }
        public ChildItemDto? Child { get; set; }
    }

    public class ChildItemDto
    {
        public int Code { get; set; }
    }

    [Test]
    public void Include_and_IncludeBase_dispatch_polymorphic_types_and_inherit_rules()
    {
        var config = new MapperConfiguration(c =>
        {
            c.CreateMap<Vehicle, VehicleDto>()
                .ForMember(d => d.BrandName, o => o.MapFrom(s => s.Brand))
                .Include<Car, CarDto>()
                .IncludeAllDerived();
            c.CreateMap<Car, CarDto>();
            c.CreateMap<Truck, TruckDto>()
                .IncludeBase<Vehicle, VehicleDto>();
            c.CreateMap<Fleet, FleetDto>();
        });
        config.AssertConfigurationIsValid();
        var mapper = config.CreateMapper();

        var carDto = mapper.Map<VehicleDto>(new Car { Brand = "Toyota", Doors = 4 });
        Assert.That(carDto, Is.TypeOf<CarDto>());
        Assert.That(carDto.BrandName, Is.EqualTo("Toyota"));
        Assert.That(((CarDto)carDto).Doors, Is.EqualTo(4));

        var fleet = mapper.Map<FleetDto>(new Fleet
        {
            Flagship = new Truck { Brand = "Volvo", Axles = 3 },
            Units = [new Car { Brand = "Honda", Doors = 2 }, new Truck { Brand = "Scania", Axles = 4 }]
        });

        Assert.That(fleet.Flagship, Is.TypeOf<TruckDto>());
        Assert.That(fleet.Flagship!.BrandName, Is.EqualTo("Volvo"));
        Assert.That(fleet.Units[0], Is.TypeOf<CarDto>());
        Assert.That(fleet.Units[1], Is.TypeOf<TruckDto>());
    }

    [Test]
    public void PreserveReferences_handles_cyclic_object_graphs_and_preserves_identity()
    {
        var config = new MapperConfiguration(c =>
            c.CreateMap<GraphNode, GraphNodeDto>().PreserveReferences());
        config.AssertConfigurationIsValid();
        var mapper = config.CreateMapper();

        var a = new GraphNode { Name = "A" };
        var b = new GraphNode { Name = "B", Peer = a };
        a.Peer = b;

        var dtoA = mapper.Map<GraphNodeDto>(a);
        Assert.That(dtoA.Name, Is.EqualTo("A"));
        Assert.That(dtoA.Peer, Is.Not.Null);
        Assert.That(dtoA.Peer!.Name, Is.EqualTo("B"));
        Assert.That(dtoA.Peer.Peer, Is.SameAs(dtoA));
    }

    [Test]
    public void NonGeneric_Map_ResolutionContext_Mapper_and_TryGetItems_work()
    {
        var expr = new MapperConfigurationExpression();
        expr.CreateMap(typeof(ChildItem), typeof(ChildItemDto));
        expr.CreateMap<ParentItem, ParentItemDto>()
            .ForMember(d => d.Child, o => o.MapFrom((s, _, _, ctx) =>
                s.Child is null ? null : ctx.Mapper.Map<ChildItemDto>(s.Child)));

        var config = new MapperConfiguration(expr);
        config.AssertConfigurationIsValid();
        var mapper = config.CreateMapper();

        var parent = new ParentItem { Id = 9, Child = new ChildItem { Code = 77 } };
        var runtimeResult = (ParentItemDto)mapper.Map(parent, typeof(ParentItem), typeof(ParentItemDto));
        Assert.That(runtimeResult.Id, Is.EqualTo(9));
        Assert.That(runtimeResult.Child?.Code, Is.EqualTo(77));

        var existing = new ParentItemDto();
        var updated = mapper.Map(parent, existing, typeof(ParentItem), typeof(ParentItemDto));
        Assert.That(updated, Is.SameAs(existing));
        Assert.That(existing.Child?.Code, Is.EqualTo(77));

        var ctxCheck = new MapperConfiguration(c =>
            c.CreateMap<ChildItem, ChildItemDto>()
                .AfterMap((s, d, ctx) =>
                {
                    if (!ctx.TryGetItems(out _))
                        d.Code += 100;
                })).CreateMapper();

        Assert.That(ctxCheck.Map<ChildItemDto>(new ChildItem { Code = 5 }).Code, Is.EqualTo(105));
        Assert.That(ctxCheck.Map<ChildItemDto>(new ChildItem { Code = 5 }, o => o.Items["x"] = 1).Code, Is.EqualTo(5));
    }
}
