using System.Net.Http.Json;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using Techora.Shared.Options;

namespace Techora.Infrastructure.Notifications;

public interface IOtpSender
{
    Task SendEmailOtpAsync(string email, string subject, string otpCode, CancellationToken ct = default);
    Task SendSmsOtpAsync(string phone, string otpCode, CancellationToken ct = default);
}

public sealed class OtpSenderService : IOtpSender
{
    private readonly MailOptions _mailOptions;
    private readonly SmsOptions _smsOptions;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<OtpSenderService> _logger;

    public OtpSenderService(
        IOptions<MailOptions> mailOptions,
        IOptions<SmsOptions> smsOptions,
        IHttpClientFactory httpClientFactory,
        ILogger<OtpSenderService> logger)
    {
        _mailOptions = mailOptions.Value;
        _smsOptions = smsOptions.Value;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task SendEmailOtpAsync(string email, string subject, string otpCode, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_mailOptions.Username) || string.IsNullOrWhiteSpace(_mailOptions.Password))
        {
            _logger.LogInformation("SMTP credentials not configured; skipped outbound email OTP delivery to masked recipient.");
            return;
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_mailOptions.FromName, _mailOptions.Username));
        message.To.Add(MailboxAddress.Parse(email));
        message.Subject = subject;
        message.Body = new TextPart("html")
        {
            Text = $"<div style='font-family:Inter,Arial,sans-serif;padding:16px'><h2>TECHORA</h2><p>Mã xác thực OTP của bạn là:</p><h1 style='letter-spacing:6px;color:#B0141B'>{otpCode}</h1><p>Mã có hiệu lực trong 2 phút. Không chia sẻ mã này với bất kỳ ai.</p></div>"
        };

        using var client = new SmtpClient();
        await client.ConnectAsync(_mailOptions.Host, _mailOptions.Port, SecureSocketOptions.StartTls, ct);
        await client.AuthenticateAsync(_mailOptions.Username, _mailOptions.Password, ct);
        await client.SendAsync(message, ct);
        await client.DisconnectAsync(true, ct);
    }

    public async Task SendSmsOtpAsync(string phone, string otpCode, CancellationToken ct = default)
    {
        if (_smsOptions.Sandbox || string.IsNullOrWhiteSpace(_smsOptions.ApiKey) || string.IsNullOrWhiteSpace(_smsOptions.SecretKey))
        {
            _logger.LogInformation("SMS sandbox mode active; skipped outbound eSMS delivery.");
            return;
        }

        var client = _httpClientFactory.CreateClient("eSms");
        var payload = new
        {
            ApiKey = _smsOptions.ApiKey,
            SecretKey = _smsOptions.SecretKey,
            Phone = phone,
            Content = string.Format(_smsOptions.OtpTemplate, otpCode),
            Brandname = _smsOptions.Brandname,
            SmsType = _smsOptions.SmsType.ToString(),
            Sandbox = _smsOptions.Sandbox ? "1" : "0"
        };

        using var resp = await client.PostAsJsonAsync(_smsOptions.ApiUrl, payload, ct);
        if (!resp.IsSuccessStatusCode)
        {
            _logger.LogWarning("eSMS gateway responded with status {StatusCode}", (int)resp.StatusCode);
        }
    }
}
