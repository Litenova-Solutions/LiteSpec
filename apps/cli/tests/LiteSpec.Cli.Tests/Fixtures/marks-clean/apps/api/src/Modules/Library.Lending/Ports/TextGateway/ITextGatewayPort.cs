namespace Library.Lending.Ports.TextGateway;

/// <implements>external-system/text-gateway</implements>
public interface ITextGatewayPort
{
    Task SendOverdueNoticeAsync(string phone, string text, CancellationToken cancellationToken);
}
