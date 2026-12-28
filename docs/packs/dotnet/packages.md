# .NET Packages

**Stack:** dotnet
**Concern:** workspace

This page states which .NET 11, LiteBus, LitePersist, and analyzer packages each layer references. It is for developers who add a package reference or configure `LiteSpec.Analyzers`.

## Concepts

### LiteBus, LitePersist, and Analyzers

LiteBus ships as focused modules for commands, queries, events, outbox, and ASP.NET Core integration so each layer references only the dispatch surface it needs. Persistence uses `LitePersist` over PostgreSQL (`Npgsql`) with compile-time `IDocumentMap<T>` and `ITableMap<T>` mappings.

`LiteSpec.Analyzers` runs as a compile-time development dependency (`PrivateAssets="all"`). It adds zero runtime dependencies so Domain stays pure BCL plus product-owned types. Verification projects use `LiteVerify` and `Testcontainers.PostgreSql`.

## Standards

### Run LiteSpec Analyzers in the Business Projects and Hosts

**ID:** `litespec/packs/dotnet/packages#run-litespec-analyzers-in-the-business-projects-and-hosts`

**Strength:** required

**Statement:** The Kernel, Platform, module, Contracts, and host projects MUST reference `LiteSpec.Analyzers` at the manifest pin with `PrivateAssets="all"`.

**Rationale:** Compile-time Roslyn analyzers catch layer breaches, retired technical buckets, vendor leaks in Domain or Application, missing options contracts, and domain encapsulation errors immediately on every build without adding runtime dependencies.

**Example:**

```xml
<ItemGroup>
  <PackageReference Include="LiteSpec.Analyzers" PrivateAssets="all" />
</ItemGroup>
```

**Reviewed for:** Does every Kernel, Platform, module, Contracts, and host project reference `LiteSpec.Analyzers` with `PrivateAssets="all"`?

## Conventions

None.
