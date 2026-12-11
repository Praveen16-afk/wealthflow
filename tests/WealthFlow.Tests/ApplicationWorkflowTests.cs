using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

public partial class TicketAdviceTests
{
    private static async Task ExerciseTicket(HttpClient client, string customer, string other, string admin, string support)
    {
        void SignIn(string token) => client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        SignIn(customer);
        var ticket = await Data(await client.PostAsJsonAsync("/api/tickets",
            new { subject = "Demo account question", category = "AccountIssues" }));
        var id = ticket.GetProperty("id").GetGuid();
        var path = $"/api/tickets/{id}";
        var message = new { content = "Please help me sign in." };
        await Data(await client.PostAsJsonAsync(path + "/messages", message));
        SignIn(other);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(path + "/messages", message)).StatusCode);

        SignIn(support);
        var agent = await Data(await client.GetAsync("/api/auth/me"));
        var assignment = new { assigneeUserId = agent.GetProperty("userId").GetGuid() };
        SignIn(admin);
        (await client.PostAsJsonAsync(path + "/assign", assignment)).EnsureSuccessStatusCode();
        SignIn(support);
        await Data(await client.PutAsJsonAsync(path + "/status", new { status = "InProgress" }));
        await Data(await client.PostAsJsonAsync(path + "/messages", new { content = "Which step failed?" }));
        SignIn(customer);
        var list = await Data(await client.GetAsync("/api/tickets"));
        Assert.Contains(list.GetProperty("items").EnumerateArray(), item => item.GetProperty("id").GetGuid() == id);
        var reopened = await Data(await client.GetAsync(path));
        Assert.Equal(2, reopened.GetProperty("messages").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, reopened.GetProperty("aiSummary").ValueKind);
    }

    private static async Task ExerciseApplication(HttpClient client, TestInbox inbox, Guid productId,
        string customer, string other, string admin, string support, bool approve)
    {
        void SignIn(string token) => client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        SignIn(customer);
        var draft = new { productId, requestedAmount = 50000, purpose = "Demo application" };
        var application = await Data(await client.PostAsJsonAsync("/api/applications", draft));
        var id = application.GetProperty("id").GetGuid();
        var path = $"/api/applications/{id}";
        var review = $"/api/admin/applications/{id}/review";
        var pdf = "%PDF-1.4\n% Synthetic test document\n%%EOF"u8.ToArray();
        async Task<HttpResponseMessage> Upload(byte[]? bytes = null)
        {
            using var form = new MultipartFormDataContent();
            var file = new ByteArrayContent(bytes ?? pdf);
            file.Headers.ContentType = new("application/pdf");
            form.Add(file, "file", "demo.pdf");
            form.Add(new StringContent("AddressProof"), "documentType");
            form.Add(new StringContent(id.ToString()), "applicationId");
            return await client.PostAsync(path + "/documents", form);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await Upload([])).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload("plain text"u8.ToArray())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload([0xff, 0xd8, 0xff])).StatusCode);
        var document = await Data(await Upload());
        var documentId = document.GetProperty("id").GetGuid();
        var download = $"{path}/documents/{documentId}/download";
        Assert.Equal(pdf, await client.GetByteArrayAsync(download));
        SignIn(other);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(download)).StatusCode);
        SignIn(support);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(download)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(review, new { action = "Approved" })).StatusCode);

        SignIn(customer);
        (await client.PostAsync(path + "/submission-otp", null)).EnsureSuccessStatusCode();
        var wrong = inbox.Code == "000000" ? "111111" : "000000";
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path + "/submit", new { code = wrong })).StatusCode);
        await Data(await client.PostAsJsonAsync(path + "/submit", new { code = inbox.Code }));
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload()).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(path, draft)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(review, new { action = "Approved" })).StatusCode);

        SignIn(admin);
        Assert.Equal(pdf, await client.GetByteArrayAsync(download));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(review, new { action = "Approved" })).StatusCode);
        await Data(await client.PostAsJsonAsync($"/api/admin/documents/{documentId}/verify", new { verificationStatus = "Verified" }));
        var decision = approve ? "Approved" : "Rejected";
        string[] steps = ["UnderReview", "DocumentsRequested", "UnderReview", decision];
        foreach (var action in steps)
        {
            var remarks = action == "Rejected" ? new string('R', 2000) : "Demo review";
            var request = new { action, remarks };
            HttpResponseMessage response;
            if (action == decision)
            {
                var reviews = await Task.WhenAll(client.PostAsJsonAsync(review, request), client.PostAsJsonAsync(review, request));
                Assert.Single(reviews, r => r.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict);
                response = Assert.Single(reviews, r => r.IsSuccessStatusCode);
            }
            else response = await client.PostAsJsonAsync(review, request);
            var result = await Data(response);
            Assert.Equal(action, result.GetProperty("status").GetString());
        }
        var detail = await Data(await client.GetAsync($"/api/admin/applications/{id}"));
        Assert.Equal(decision, detail.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(review, new { action = "UnderReview" })).StatusCode);

        SignIn(customer);
        var final = await Data(await client.GetAsync(path));
        Assert.Equal(decision, final.GetProperty("status").GetString());
        if (!approve) Assert.Equal(2000, final.GetProperty("adminRemarks").GetString()!.Length);
        var history = await Data(await client.GetAsync(path + "/history"));
        Assert.Equal(6, history.GetArrayLength());
    }
}
