using AutoMapper;
using Microsoft.Extensions.DependencyInjection;

var config = new MapperConfiguration(c => c.AddProfile<CustomerProfile>());
config.AssertConfigurationIsValid();
var mapped = config.CreateMapper().Map<CustomerDto>(new Customer { Id = 7, Name = "Ada" });
if (mapped.Id != 7 || mapped.DisplayName != "Ada")
    throw new Exception("Package mapping failed.");

Console.WriteLine(config.ExplainMap<Customer, CustomerDto>());
var services = new ServiceCollection();
services.AddAutoMapper(typeof(CustomerProfile));
if (!services.Any(d => d.ServiceType == typeof(IMapper)))
    throw new Exception("IMapper registration missing.");

var invalid = new MapperConfiguration(c => c.CreateMap<Customer, IncompleteDto>());
try
{
    invalid.AssertConfigurationIsValid();
    throw new Exception("Unmapped member accepted.");
}
catch (AutoMapperConfigurationException e) when (e.Message.Contains("Email") && e.Message.Contains("ForMember"))
{
    Console.WriteLine(e.Message);
}

Console.WriteLine($"Consumer runtime: {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}");
Console.WriteLine("PACKAGE_CONSUMER_PASS");

public class CustomerProfile : Profile
{
    public CustomerProfile() => CreateMap<Customer, CustomerDto>()
        .ForMember(d => d.DisplayName, o => o.MapFrom(s => s.Name));
}

public class Customer { public int Id { get; set; } public string? Name { get; set; } }
public class CustomerDto { public int Id { get; set; } public string? DisplayName { get; set; } }
public class IncompleteDto { public int Id { get; set; } public string? Email { get; set; } }
