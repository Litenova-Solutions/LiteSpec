# __PROJECT__

Runnable LiteSpec starter built on .NET 11, PostgreSQL 18, LitePersist, LiteBus 8.3+, LiteVerify, ASP.NET Core Minimal APIs, and Svelte 5.

## Structure

- `.litespec/`: Intent and Behavior YAML specifications formatted at 88 columns.
- `apps/api/src/__NAMESPACE__.Kernel/`: Shared domain base types (`AggregateRoot<TId>`, `Entity<TId>`, `IValueObject`, `IDomainState`, `IDomainEvent`, `DomainException`, `Money`, `Currency`).
- `apps/api/Modules/Spending/`: Complete vertical-slice `Spending` module (`__NAMESPACE__.Spending.Contracts`, `__NAMESPACE__.Spending`, `__NAMESPACE__.Spending.Verification`).
- `apps/api/src/Hosts/__NAMESPACE__.WebApi/`: ASP.NET Core Minimal API host wiring LitePersist, LiteBus, and `SpendingModule`.
- `packages/api/`: OpenAPI contract (`openapi/openapi.json`) and typed TypeScript client (`@__SCOPE__/api`).
- `apps/web/`: Svelte 5 + Tailwind CSS v4 frontend consuming `@__SCOPE__/api`.

## Commands

```bash
dotnet build apps/api/__NAMESPACE__.slnx -v minimal
dotnet run --no-build --project apps/api/Modules/Spending/__NAMESPACE__.Spending.Verification
dotnet litespec sync --check
dotnet litespec check
```
