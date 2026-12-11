using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.Identity.Services;
using Xunit;

public partial class TicketAdviceTests
{
    [PostgresFact]
    public Task CustomerCanVerifySignInAndApplyForEveryProduct() => WithTestDatabase(async _ =>
    {
        var inbox = new TestInbox();
        using var storage = new TemporaryStorage();
        using var factory = CreateFactory(new GeminiStub()).WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Otp:HashingSecret"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
                ["Turnstile:SecretKey"] = "test-only", ["Turnstile:ExpectedHostname"] = "localhost",
                ["Storage:Local:RootPath"] = storage.Path
            }));
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<ITransactionalEmail>(inbox);
                services.AddHttpClient<TurnstileService>().ConfigurePrimaryHttpMessageHandler(() => new TestCaptcha());
            });
        });
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var email = $"{Guid.NewGuid():N}@example.test";
        var password = "Aa1!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var registration = new { email, password, confirmPassword = password, captchaToken = "register-" + Guid.NewGuid() };
        var failedCaptcha = registration with { captchaToken = "wrong-action" };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/register", failedCaptcha)).StatusCode);
        var pending = await Data(await client.PostAsJsonAsync("/api/auth/register", registration));
        var challengeId = pending.GetProperty("challengeId").GetGuid();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/register", registration)).StatusCode);
        var verification = new { challengeId, code = inbox.Code };
        await Data(await client.PostAsJsonAsync("/api/auth/verify-email", verification));
        Assert.Single(inbox.Welcomes, email);
        Assert.False((await client.PostAsJsonAsync("/api/auth/verify-email", verification)).IsSuccessStatusCode);
        Assert.Single(inbox.Welcomes);

        async Task<JsonElement> Login(string address, string role) =>
            await Data(await client.PostAsJsonAsync("/api/auth/login",
                new { email = address, password, role, captchaToken = "login-" + Guid.NewGuid() }));

        var login = await Login(email, "Customer");
        Assert.Equal("Customer", login.GetProperty("roles").EnumerateArray().Single().GetString());
        var refresh = new { refreshToken = login.GetProperty("refreshToken").GetString() };
        var rotations = await Task.WhenAll(client.PostAsJsonAsync("/api/auth/refresh", refresh),
            client.PostAsJsonAsync("/api/auth/refresh", refresh));
        Assert.Single(rotations, r => r.StatusCode == HttpStatusCode.Unauthorized);
        var session = await Data(Assert.Single(rotations, r => r.IsSuccessStatusCode));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/refresh", refresh)).StatusCode);
        var customer = session.GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", customer);
        var profile = new
        {
            firstName = "Demo", lastName = "Customer", phoneNumber = "0000000000", dateOfBirth = "1995-01-01T00:00:00Z",
            addressLine1 = "Demo Street", addressLine2 = "Unit 1", city = "Demo", state = "Demo",
            postalCode = "000000", country = "India", employmentStatus = "Employed", annualIncome = 500000
        };
        await Data(await client.PostAsJsonAsync("/api/profile", profile));
        await Data(await client.PutAsJsonAsync("/api/profile", profile));
        await Data(await client.GetAsync("/api/profile"));
        var products = (await Data(await client.GetAsync("/api/products"))).GetProperty("items");
        Assert.Equal(4, products.GetArrayLength());
        var draft = new { productId = products[0].GetProperty("id").GetGuid(), requestedAmount = 50000 };
        var drafts = await Task.WhenAll(Enumerable.Range(0, 3).Select(async _ =>
            await Data(await client.PostAsJsonAsync("/api/applications", draft))));
        Assert.Equal(3, drafts.Select(d => d.GetProperty("referenceNumber").GetString()).Distinct().Count());

        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        async Task<string> CreateAccount(string role)
        {
            var address = $"{Guid.NewGuid():N}@example.test";
            var user = new ApplicationUser { Email = address, UserName = address, EmailConfirmed = true };
            Assert.True((await users.CreateAsync(user, password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
            return (await Login(address, role)).GetProperty("accessToken").GetString()!;
        }
        var admin = await CreateAccount("Admin");
        var other = await CreateAccount("Customer");
        var support = await CreateAccount("SupportAgent");
        await ExerciseTicket(client, customer, other, admin, support);
        var approve = true;
        foreach (var product in products.EnumerateArray())
        {
            await ExerciseApplication(client, inbox, product.GetProperty("id").GetGuid(), customer, other, admin, support, approve);
            approve = !approve;
        }
        client.DefaultRequestHeaders.Authorization = new("Bearer", customer);
        var notifications = (await Data(await client.GetAsync("/api/notifications"))).GetProperty("items");
        Assert.Contains(notifications.EnumerateArray(), n => n.GetProperty("title").GetString() == "Application Approved");
        Assert.Contains(notifications.EnumerateArray(), n => n.GetProperty("title").GetString() == "Application Rejected");
        var id = notifications[0].GetProperty("id").GetGuid();
        (await client.PutAsync($"/api/notifications/{id}/read", null)).EnsureSuccessStatusCode();
        var logout = new { refreshToken = session.GetProperty("refreshToken").GetString() };
        (await client.PostAsJsonAsync("/api/auth/revoke", logout)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/refresh", logout)).StatusCode);
    });

    private static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
    }

    private sealed class TestInbox : ITransactionalEmail
    {
        public string Code { get; private set; } = "";
        public List<string> Welcomes { get; } = [];
        public Task<bool> SendOtpAsync(string address, string code, int expirationMinutes, bool application)
        {
            Code = code;
            return Task.FromResult(true);
        }

        public Task<bool> SendWelcomeAsync(string address)
        {
            Welcomes.Add(address);
            return Task.FromResult(true);
        }
    }

    private sealed class TestCaptcha : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var body = await request.Content!.ReadFromJsonAsync<JsonElement>(token);
            var action = body.GetProperty("response").GetString()!.Split('-')[0];
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { success = true, hostname = "localhost", action }) };
        }
    }

    private sealed class TemporaryStorage : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("wealthflow-kyc-").FullName;
        public void Dispose() => Directory.Delete(Path, true);
    }
}
