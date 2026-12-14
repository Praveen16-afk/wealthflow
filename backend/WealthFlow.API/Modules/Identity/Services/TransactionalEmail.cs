using System.Text.Encodings.Web;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using WealthFlow.API.Modules.Banking.Enums;

namespace WealthFlow.API.Modules.Identity.Services;

public sealed class TransactionalEmail(IOptions<EmailOptions> options, ILogger<TransactionalEmail> logger)
    : ITransactionalEmail
{
    public Task<bool> SendOtpAsync(string address, string code, int expirationMinutes, bool application)
    {
        var purpose = application ? "confirm your WealthFlow application submission" : "verify your WealthFlow email address";
        var subject = application ? "Confirm your WealthFlow application" : "Verify your WealthFlow email";
        var text = $"Use {code} to {purpose}. The code expires in {expirationMinutes} minutes. Never share this code. If you did not request it, you can ignore this email.";
        var html = $"""
            <!doctype html><html lang="en"><meta charset="utf-8"><title>{subject}</title>
            <body style="margin:0;padding:24px;background:#f7f5ef;color:#0b1d3a;font-family:Arial,sans-serif">
              <main style="max-width:520px;margin:auto;padding:24px;background:#fff;border:1px solid #dde3e5">
                <p style="color:#0f766e;font-weight:bold">WealthFlow</p>
                <h1 style="font-size:24px">{subject}</h1>
                <p>Use this code to {purpose}.</p>
                <p style="font-size:32px;font-weight:bold;letter-spacing:6px">{code}</p>
                <p>The code expires in {expirationMinutes} minutes. Never share it.</p>
                <p>If you did not request this code, you can ignore this email.</p>
              </main>
            </body></html>
            """;
        return SendAsync(address, subject, text, html);
    }

    public async Task<bool> SendWelcomeAsync(string address)
    {
        var signInUrl = options.Value.SignInUrl;
        if (!Uri.TryCreate(signInUrl, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(url.UserInfo))
        {
            logger.LogWarning("Welcome email requires an HTTPS sign-in URL.");
            return false;
        }
        try
        {
            var folder = Path.Combine(AppContext.BaseDirectory, "Modules", "Identity", "EmailTemplates");
            var html = await File.ReadAllTextAsync(Path.Combine(folder, "Welcome.html"));
            var text = await File.ReadAllTextAsync(Path.Combine(folder, "Welcome.txt"));
            return await SendAsync(address, "Welcome to WealthFlow",
                text.Replace("{{sign_in_url}}", url.AbsoluteUri, StringComparison.Ordinal),
                html.Replace("{{sign_in_url}}", HtmlEncoder.Default.Encode(url.AbsoluteUri), StringComparison.Ordinal));
        }
        catch (IOException)
        {
            logger.LogWarning("Welcome email template could not be read.");
            return false;
        }
    }

    public Task<bool> SendApplicationStatusAsync(string address, string reference, string product, ApplicationStatus status)
    {
        var (subject, text, html) = ApplicationStatusMessage(reference, product, status);
        return SendAsync(address, subject, text, html);
    }

    internal static (string Subject, string Text, string Html) ApplicationStatusMessage(
        string reference, string product, ApplicationStatus status)
    {
        var message = status switch
        {
            ApplicationStatus.Submitted => "We received your application. We'll let you know when our team starts reviewing it.",
            ApplicationStatus.UnderReview => "Our team has started reviewing your application. We'll notify you when a decision is made.",
            ApplicationStatus.Approved => "We're pleased to confirm that your application has been approved.",
            ApplicationStatus.Rejected => "We're sorry we couldn't approve your application. You can view the reason in your dashboard.",
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };
        var label = status.ToDisplayString();
        var heading = status == ApplicationStatus.Submitted ? "Application Submitted Successfully" : $"Application {label}";
        var subject = $"WealthFlow – {heading}";
        const string instruction = "Sign in to your WealthFlow dashboard and open My applications for details.";
        const string disclaimer = "This is an automated notification. Please do not reply to this email.";
        var text = $"""
            {subject}

            Dear customer,
            {message}

            Application reference: {reference}
            Product: {product}
            Status: {label}

            {instruction}

            Kind regards, The WealthFlow Team
            {disclaimer}
            """;
        var encoder = HtmlEncoder.Default;
        var html = $"""
            <!doctype html><html lang="en"><meta charset="utf-8"><title>{encoder.Encode(heading)}</title>
            <body style="margin:0;padding:24px;background:#f7f5ef;color:#0b1d3a;font:16px/1.5 Arial,sans-serif">
              <div style="max-width:520px;margin:auto;padding:24px;background:#fff;border:1px solid #dde3e5">
                <strong style="color:#0f766e;font-size:20px">WealthFlow</strong>
                <h1 style="font-size:24px">{encoder.Encode(heading)}</h1>
                <p>Dear customer,</p><p>{encoder.Encode(message)}</p>
                <p style="background:#f0fdfa;padding:16px;border-left:4px solid #0f766e">
                  Application reference: <strong>{encoder.Encode(reference)}</strong><br>
                  Product: {encoder.Encode(product)}<br>Status: <strong>{encoder.Encode(label)}</strong>
                </p>
                <p>{instruction}</p>
                <p>Kind regards,<br>The WealthFlow Team</p>
                <p style="color:#526276;font-size:13px">{disclaimer}</p>
              </div>
            </body></html>
            """;
        return (subject, text, html);
    }

    private async Task<bool> SendAsync(string address, string subject, string text, string html)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.Host) || string.IsNullOrWhiteSpace(settings.Username) ||
            string.IsNullOrWhiteSpace(settings.Password) ||
            !MailboxAddress.TryParse(settings.SenderEmail, out var sender) ||
            !MailboxAddress.TryParse(address, out var recipient))
        {
            logger.LogWarning("Transactional email is not configured or the recipient address is invalid.");
            return false;
        }

        var message = new MimeMessage { Subject = subject, Body = new BodyBuilder { TextBody = text, HtmlBody = html }.ToMessageBody() };
        message.From.Add(new MailboxAddress(settings.SenderName, sender.Address));
        message.To.Add(recipient);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try
        {
            using var smtp = new SmtpClient();
            var tls = settings.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
            await smtp.ConnectAsync(settings.Host, settings.Port, tls, timeout.Token);
            await smtp.AuthenticateAsync(settings.Username, settings.Password, timeout.Token);
            var result = await smtp.SendAsync(new SmtpSendRequest(message), timeout.Token);
            return result.AcceptedRecipients.Count > 0;
        }
        catch (Exception ex) when (ex is IOException or MailKit.CommandException or MailKit.ProtocolException or
            MailKit.Security.AuthenticationException or System.Security.Authentication.AuthenticationException or
            System.Net.Sockets.SocketException or OperationCanceledException or InvalidOperationException or ArgumentException)
        {
            logger.LogWarning("Transactional email failed ({FailureType}).", ex.GetType().Name);
            return false;
        }
    }
}
