namespace Library.Lending.Ports.TextGateway;

/// <implements>external-system/text-gateway</implements>
public interface ITextGatewayPort
{
    Task SendOverdueNoticeAsync(Guid readerId, CancellationToken cancellationToken);

    Task<string> ReceiveDeliveryReceiptAsync(CancellationToken cancellationToken);
}
