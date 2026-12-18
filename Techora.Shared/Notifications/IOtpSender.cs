namespace Techora.Shared.Notifications;

public interface IOtpSender
{
    Task SendEmailOtpAsync(string email, string subject, string otpCode, CancellationToken ct = default);
    Task SendSmsOtpAsync(string phone, string otpCode, CancellationToken ct = default);
}
