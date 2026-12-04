namespace Library.Lending.Ports.TextGateway;

/// <implements>external-system/text-gateway</implements>
/// <follows>decision/0002-store-loans-as-documents</follows>
public interface ITextGatewayPort
{
    Task SendOverdueNoticeAsync(string phone, string text, CancellationToken cancellationToken);
}
