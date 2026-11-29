# Per-call mapping context

This opt-in consumer is a migration regression probe, not part of the default
green suite. The source is identical in both runs and contains no application
code or credentials. It checks that a resolver reads a different value on each
call to the same mapper.

From this directory, with the .NET 10 SDK:

```sh
dotnet run -c Release
dotnet run -c Release -p:ProbeAdinet=true
```

The reference must print `PER_CALL_ITEMS_PASS`. The second command needs the
local 0.1.0 package in the repository's artifacts directory. It must
print the same marker. Preview.1 failed to compile this unchanged consumer.
