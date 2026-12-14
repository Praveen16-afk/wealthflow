using WealthFlow.API.Modules.Banking.Enums;

namespace WealthFlow.API.Modules.Identity.Services;

public interface ITransactionalEmail
{
    Task<bool> SendOtpAsync(string address, string code, int expirationMinutes, bool application);
    Task<bool> SendWelcomeAsync(string address);
    Task<bool> SendApplicationStatusAsync(string address, string reference, string product, ApplicationStatus status);
}
