# Verify the local Adinet.Mapping package

This standalone NUnit project uses the .NET 10 SDK. It references the library
as a NuGet package, not as a source project. The three tests check new object
mapping, updating an existing object without losing its note, and rejection
of an incomplete configuration.

From this directory:

```sh
dotnet pack ../../src/Adinet.Mapping -c Release -o ../../artifacts -p:AdinetMappingVersion=0.3.0-dev.1
dotnet test -p:AdinetMappingVersion=0.3.0-dev.1
```

Expected: three passed, zero failed. The local NuGet configuration selects
the artifacts directory for Adinet.Mapping and NuGet.org for test dependencies.
If you rebuild the same development version, restore into a fresh package cache
to avoid testing a previously cached build.
