using LiteBus.Queries.Abstractions;

namespace __NAMESPACE__.Ordering.Application.Orders.ListOrders;

/// <summary>
///     Streams all customer orders ordered newest first.
/// </summary>
/// <implements>use-case/ordering.list-orders#inputs</implements>
internal sealed class ListOrdersQuery : IStreamQuery<ListOrdersQueryResult>;
