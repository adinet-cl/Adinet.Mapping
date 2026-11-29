# Adinet.Mapping

Adinet.Mapping is an independent MIT-licensed .NET 8+ object mapper. Version 0.1.0 targets the **source syntax of the AutoMapper 14 subset documented below**. It does not reference AutoMapper, claim affiliation, or replace its assembly for precompiled consumers.

## Install and migrate

1. On a migration branch, remove the original `AutoMapper` package reference. Do not reference both assemblies in the same consumer. Third-party assemblies built against the original must also be migrated and rebuilt.
2. With the .NET 8 SDK or newer, install the package from a configured feed that contains the release:

   ```sh
   dotnet add package Adinet.Mapping --version 0.1.0
   ```

   For an unpublished build, add the directory containing the verified `.nupkg` as a local NuGet source first. Keep a source for the Microsoft dependency.
3. Keep `using AutoMapper;`, rebuild, call `AssertConfigurationIsValid()` and run your application's mapping tests before switching traffic.

```csharp
using AutoMapper;

var config = new MapperConfiguration(cfg => cfg.AddProfile<CustomerProfile>());
config.AssertConfigurationIsValid();
var dto = config.CreateMapper().Map<CustomerDto>(new Customer { Id = 7, Name = "Ada" });
Console.WriteLine(dto.DisplayName); // Ada
Console.WriteLine(config.ExplainMap<Customer, CustomerDto>());
// Id <- Id
// DisplayName <- s.Name

public class CustomerProfile : Profile
{
    public CustomerProfile() => CreateMap<Customer, CustomerDto>()
        .ForMember(d => d.DisplayName, o => o.MapFrom(s => s.Name));
}

public class Customer { public int Id { get; set; } public string? Name { get; set; } }
public class CustomerDto { public int Id { get; set; } public string? DisplayName { get; set; } }
```

In ASP.NET Core, `builder.Services.AddAutoMapper(typeof(CustomerProfile));` scans the marker's assembly. Inject `IMapper` as before. The package depends on Microsoft DI abstractions, not the ASP.NET Core shared runtime.

## Compatibility boundary

Use per-call items in a four-argument member resolver:
`o.MapFrom((source, destination, previous, ctx) => (string)ctx.Items["label"])`.
Pass the value with `mapper.Map<MyDto>(source, opts => opts.Items["label"] = "example")`.
Nested maps and collection elements share that call's items, not those of other calls.
Both `mapper.Map<Source, Dto>(source, null)` and
`mapper.Map<Source, Dto>(source, opts => opts.Items["label"] = "example")`
work with a regular DTO and a fully qualified mapper type, without importing AutoMapper extensions.

Custom implementations of `IMemberConfigurationExpression` do
not need to implement the contextual overload to keep compiling. If invoked
on a custom implementation that does not support it, the overload throws
`NotSupportedException`. The built-in mapper supports contextual resolvers.

Use `.AfterMap((source, destination, context) => ...)` to run an action after
member mapping. Actions run in registration order and receive the current
map call's context. They can update a class instance, but a struct is passed
as a copy by value, matching AutoMapper 14. Use `ForMember` to set properties
reflected in the returned struct. Only the three-argument
configuration overload is supported; per-call actions and `AfterMap<TAction>()`
are not supported.

Existing custom `IMapper` implementations can keep their original methods.
Per-call options are supported by the built-in mapper; custom implementations
that do not implement those overloads throw `NotSupportedException` when called.

Use `cfg.AddMaps(assembly)` to discover concrete `Profile` classes. For
startup code migrated from AutoMapper 14, the supported subset of
`AutoMapper.Internal.IProfileExpressionInternal.ForAllMaps` can apply
`MaxDepth` when `typeMap.MaxDepth == 0`. The configured limit counts
repeated source/destination mappings on the active branch. The global rule
does not change a profile reused in a different configuration. At the limit,
recursive references are cut off and the built-in list conversion returns an
empty list. An explicitly registered list map takes precedence and can produce
a non-empty list.
Other internal configuration APIs and attribute-based maps are not supported.

| Supported in 0.1.0 | Not a drop-in replacement for |
| --- | --- |
| `Profile`, `CreateMap`, generic or instance `AddProfile` | Open generic maps, inherited map configuration, assembly-name registration |
| Same-name public instance properties; direct `ForMember`, `MapFrom`, `Ignore` | Fields, automatic flattening, custom naming, resolvers, automatic scalar coercion |
| `Map<TDestination>`, `Map<TSource, TDestination>`, map into an existing object | Constructor parameters, mapping into existing child/collection instances, reference preservation |
| Explicit nested maps; arrays and common list destinations; null collections become empty | Dictionaries, arbitrary collection types and cyclic graphs |
| `AssertConfigurationIsValid`, `ExplainMap`, marker-type DI registration | `ProjectTo` / EF query translation, `ReverseMap`, binary compatibility |

Use concrete destinations with a public parameterless constructor. Diagnostics describe the rules without reading application data. Validate at startup or in tests: unmapped members otherwise keep their destination values. For example, `Email: unmapped` means you can map it explicitly with `ForMember(d => d.Email, o => o.MapFrom(...))` or intentionally ignore it.

## Versioning and release tags

The package version is defined once in `Directory.Build.props`. A release tag
`vX.Y.Z` must point to the exact commit used to build package version `X.Y.Z`.
Prereleases use matching names such as `v0.1.0-rc.2` and `0.1.0-rc.2`.
Use annotated tags only after checking the final package on the supported runtimes.
Never move or overwrite a published tag or reuse a published package version;
make a new version for a correction. Source publication, tagging, and NuGet
publication are separate steps. A tag alone does not mean the package is on NuGet.

## Verification commands

- With the .NET 8 SDK, `dotnet test tests/Compatibility` checks the replacement and its diagnostics using the .NET 8 test host. It does not use AutoMapper. With SDK 10, you can also open `Adinet.Mapping.slnx`; install the .NET 8 ASP.NET Core runtime to run the default tests, or use `-p:ContractTestFramework=net10.0` for a separate .NET 10 check.
- `dotnet test tests/Reference14` runs the same consumer contract against the original, pinned 14.0.0 package in a separate test assembly. It is an optional development oracle, **not** a production dependency; [NuGet flags security advisories on that version](https://www.nuget.org/packages/AutoMapper/14.0.0).
- For a stable build, start from a fresh HTTPS clone of the [official source repository](https://github.com/adinet-cl/Adinet.Mapping). Confirm independently that the intended commit is available there before running `dotnet pack src/Adinet.Mapping -c Release -o artifacts`. Local Git tracking references alone are not proof of publication. For an unpublished development build, use `-p:AdinetMappingVersion=0.1.0-dev.1` instead.
- To test those exact bytes, use a fresh NuGet package cache and a feed that serves only the local build for the ID `Adinet.Mapping`. Run `dotnet test tests/Compatibility -p:TestPackedLibrary=true` and `dotnet run --project tests/PackageConsumer -c Release`. For a development prerelease, pass the same version override to both commands.
