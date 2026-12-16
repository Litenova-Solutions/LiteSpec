using System.CodeDom.Compiler;
using Library.Lending.Domain.Copies;
using Library.Lending.Domain.Holds;
using Library.Lending.Domain.Loans;

namespace Library.Lending;

/// <summary>The generated wiring the lending module root calls: its outbox harvest registrations.</summary>
[GeneratedCode("LiteSpec", "7.0.0")]
public static class LendingModuleWiring
{
    /// <summary>Registers the domain event harvesting of every lending aggregate for outbox delivery.</summary>
    public static void RegisterDomainEventHarvest()
    {
        Harvest<Copy>();
        Harvest<Hold>();
        Harvest<Loan>();
    }

    /// <summary>Harvests the domain events of one aggregate root for outbox delivery.</summary>
    /// <typeparam name="TRoot">The aggregate root type.</typeparam>
    private static void Harvest<TRoot>()
    {
    }
}
