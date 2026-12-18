# Adinet.Mapping

Adinet.Mapping is an independent MIT-licensed .NET 8+ object mapper. It provides a source-compatible replacement for the AutoMapper 14 core API with a unified expression-tree compiler, zero-reflection hot paths, and compile-time/startup diagnostics. It does not reference AutoMapper, claim affiliation, or replace its assembly for precompiled consumers.

## Install and migrate

1. On a migration branch, remove the original `AutoMapper` package reference. Do not reference both assemblies in the same consumer. Third-party assemblies built against the original must also be migrated and rebuilt.
2. With the .NET 8 SDK or newer, install the package from a configured feed that contains the release:

   ```sh
   dotnet add package Adinet.Mapping --version 0.3.0
   ```

   For an unpublished build, add the directory containing the verified `.nupkg` as a local NuGet source first. Keep a source for the Microsoft dependency.
3. Keep `using AutoMapper;`, rebuild, call `AssertConfigurationIsValid()` (and optionally `CompileMappings()`), and run your application's mapping tests before switching traffic.

```csharp
using AutoMapper;

var config = new MapperConfiguration(cfg => cfg.AddProfile<CustomerProfile>());
config.AssertConfigurationIsValid();
config.CompileMappings();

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

In ASP.NET Core, `builder.Services.AddAutoMapper(typeof(CustomerProfile));` (alongside `Assembly[]`, `Action<IMapperConfigurationExpression>`, `Action<IServiceProvider, IMapperConfigurationExpression>`, and `ServiceLifetime` overloads) scans assemblies for `Profile` subclasses and registers `IValueResolver`, `IMemberValueResolver`, `IValueConverter`, `ITypeConverter`, and `IMappingAction` implementations automatically. Inject `IMapper` as before. The package depends on `Microsoft.Extensions.DependencyInjection.Abstractions` and includes XML documentation (`Adinet.Mapping.xml`), without depending on the ASP.NET Core shared runtime.

## Engine & performance architecture

- **Unified expression-tree compiler**: All maps—including convention properties, `ForMember` expressions, null-safe chained member paths, nested object graphs, constructors/records, and collections—compile to strongly typed delegates (`Func<TSource, TDestination, bool, int, ResolutionContext, TDestination>`) with zero boxing on typed `Map<TSource, TDestination>` calls, `MemberInit` construction, and elided `try/catch` blocks on compiler-generated auto-properties and lossless numeric widenings.
- **Inlined collection loops & zero-allocation kernels**: Inlines non-recursive element mappings directly into compiled `List<T>` and `T[]` loops, uses `CollectionsMarshal.AsSpan` and pre-sized arrays/lists with hoisted element delegates for fallback/generic paths (`List<T>`, `T[]`, `HashSet<T>`, `Dictionary<TKey, TValue>`, custom `ICollection<T>`), and provides `MapSpan<TSource, TDestination>` for zero container allocations.
- **O(1) dispatch & startup metadata cache**: Type metadata (`TypeDetails`) and flattening paths (`FlatteningResolver`) are cached per type, runtime plan tables are stored in `FrozenDictionary` with reference-identity `Type` comparison, and compiled fast-new element delegates cache without `hasExisting`/depth boilerplate.

## Compatibility boundary

- **Per-call options & context**: Supports `opts.Items`, `opts.State`, `opts.BeforeMap`, `opts.AfterMap`, `opts.ConstructServicesUsing`, `ResolutionContext.Mapper`, `ResolutionContext.TryGetItems`, and 2/3/4-argument contextual `MapFrom` resolvers.
- **Constructors, records & flattening**: Automatically maps positional `record`s and parameterized constructors (including default parameters), `ConstructUsing`, `ForCtorParam`, `DisableCtorValidation`, `GetXxx()` getters, and recursive PascalCase flattening (`Customer.Address.City` → `CustomerAddressCity`).
- **Rich member & map configuration**: Supports `ReverseMap()` (including `ForMember` and flattened `ForPath` reversal), `ForPath`, `ForAllMembers`, `ForMember(string, ...)`, `Condition`, `PreCondition`, `NullSubstitute`, `SetMappingOrder`, `BeforeMap`/`AfterMap` (2-arg, 3-arg, and `<TAction>`), `IValueResolver`, `IMemberValueResolver`, `IValueConverter`, `ITypeConverter` / `ConvertUsing`, `MemberList` (`Destination`, `Source`, `None`), `ForSourceMember`, `AllowNullCollections`, `AllowNullDestinationValues`, `AddGlobalIgnore`, and `ShouldMapProperty`.
- **Polymorphism & cyclic graphs**: Supports `Include`, `IncludeBase`, `IncludeAllDerived`, `PreserveReferences()`, `MaxDepth` (including `AutoMapper.Internal.IProfileExpressionInternal.ForAllMaps`), non-generic `CreateMap(Type, Type)` and `Map(object?, Type, Type)` overloads, and `MapperConfigurationExpression`.
- **Built-in conversions**: Handles `Nullable<T>` lifting/unwrapping, numeric conversions, `Enum` ↔ `Enum`/`string`/numeric conversions, `ToString()`, `string` parsing (`Guid`, primitives, dates), implicit/explicit conversion operators, `HashSet<T>`/`ISet<T>`, and `Dictionary<TKey, TValue>`/`IReadOnlyDictionary<TKey, TValue>`.
- **Backwards-compatible interfaces**: Custom `IMapper`, `IConfigurationProvider`, and `IMemberConfigurationExpression` implementations keep compiling; unsupported default-interface members throw `NotSupportedException`.

## Modern .NET extensions & preventive diagnostics

Adinet.Mapping adds additive APIs (also in the `AutoMapper` namespace) beyond AutoMapper 14:

- **`MapSpan<TSource, TDestination>(ReadOnlySpan<TSource>, Span<TDestination>)`**: Maps directly into caller-provided `stackalloc` or `ArrayPool<T>` buffers with zero container allocations (and 0 B total heap allocations for struct-to-struct maps).
- **`MapStream<TSource, TDestination>(IAsyncEnumerable<TSource>, CancellationToken)`**: Lazily maps async sequences element by element without buffering the whole stream in memory.
- **`TryMap`**: Typed (`TryMap<TSource, TDestination>`) and untyped (`TryMap<TDestination>`) helpers returning `bool` + `out error` instead of throwing in batch loops.
- **`AnalyzeConfiguration()` & `ExplainAllMaps()`**: Static configuration auditing returning `ConfigurationAnalysisReport` (`ThrowIfErrors()`, `ThrowIfWarningsOrErrors()`) covering validation errors, `UnguardedReferenceCycle` (Tarjan SCC across maps lacking `PreserveReferences()` or `MaxDepth(...)`), `NarrowingConversion`, `NullableToNonNullableValue`, and `RuntimeStringParsing`, plus sorted full-configuration explanations.

| Supported | Not a drop-in replacement for |
| --- | --- |
| `Profile`, `CreateMap` (generic & `Type`), `ReverseMap`, `Include`/`IncludeBase`/`IncludeAllDerived` | `ProjectTo<T>()` / `IQueryable` EF Core SQL translation |
| Convention properties, flattening (`CustomerAddressCity`, `GetXxx()`), `ForMember`, `ForPath`, `ForAllMembers` | Attribute-based maps (`[AutoMap]`, `[Ignore]`, `[SourceMember]`) |
| Records & parameterized constructors (`ConstructUsing`, `ForCtorParam`), `ConvertUsing`, resolvers & converters | Open generic maps (`CreateMap(typeof(Src<>), typeof(Dst<>))`) |
| `Condition`, `PreCondition`, `NullSubstitute`, `SetMappingOrder`, `BeforeMap`/`AfterMap`, `PreserveReferences`, `MaxDepth` | Custom `INamingConvention` (`snake_case`), dynamic `ProxyGenerator` |
| `Map<TDestination>`, `Map<TSource, TDestination>`, non-generic `Map(object, Type, Type)`, built-in scalar/enum/collection conversions | `AssertConfigurationIsValid` on getter-only collections without `Ignore` |
| `AssertConfigurationIsValid` (`MemberList.Destination`/`Source`/`None`), `ExplainMap`, `CompileMappings`, full DI registration | Binary compatibility with precompiled `AutoMapper.dll` consumers |

## Versioning and release tags

The package version is defined once in `Directory.Build.props`. A release tag
`vX.Y.Z` must point to the exact commit used to build package version `X.Y.Z`.
Prereleases use matching names such as `v0.3.0-rc.1` and `0.3.0-rc.1`.
Use annotated tags only after checking the final package on the supported runtimes.
Never move or overwrite a published tag or reuse a published package version;
make a new version for a correction. Source publication, tagging, and NuGet
publication are separate steps. A tag alone does not mean the package is on NuGet.

## Verification commands

- With the .NET 8 SDK, `dotnet test tests/Compatibility` checks the replacement and its diagnostics using the .NET 8 test host. It does not use AutoMapper. With SDK 10, you can also open `Adinet.Mapping.slnx`; install the .NET 8 ASP.NET Core runtime to run the default tests, or use `-p:ContractTestFramework=net10.0` for a separate .NET 10 check.
- `dotnet test tests/Reference14` runs the same consumer contract against the original, pinned 14.0.0 package in a separate test assembly. It is an optional development oracle, **not** a production dependency; [NuGet flags security advisories on that version](https://www.nuget.org/packages/AutoMapper/14.0.0).
- For a stable build, start from a fresh HTTPS clone of the [official source repository](https://github.com/adinet-cl/Adinet.Mapping). Confirm independently that the intended commit is available there before running `dotnet pack src/Adinet.Mapping -c Release -o artifacts`. Local Git tracking references alone are not proof of publication. For an unpublished development build, use `-p:AdinetMappingVersion=0.3.0-dev.1` instead.
- To test those exact bytes, use a fresh NuGet package cache and a feed that serves only the local build for the ID `Adinet.Mapping`. Run `dotnet test tests/Compatibility -p:TestPackedLibrary=true` and `dotnet run --project tests/PackageConsumer -c Release`. For a development prerelease, pass the same version override to both commands.
