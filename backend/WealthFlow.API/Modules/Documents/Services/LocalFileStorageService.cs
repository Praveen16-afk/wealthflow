using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using WealthFlow.API.Modules.Documents.Configuration;

namespace WealthFlow.API.Modules.Documents.Services;

public class LocalFileStorageService : IFileStorageService
{
    private readonly LocalStorageOptions _options;
    private readonly ILogger<LocalFileStorageService> _logger;

    public LocalFileStorageService(IOptions<LocalStorageOptions> options, ILogger<LocalFileStorageService> logger)
    {
        _options = options.Value;
        _logger = logger;

        if (!Directory.Exists(_options.RootPath))
        {
            Directory.CreateDirectory(_options.RootPath);
        }
    }

    public async Task<string> UploadAsync(Stream fileStream, string fileName, string contentType, string storageKey, CancellationToken cancellationToken = default)
    {
        var fullPath = GetFullPath(storageKey);
        var directory = Path.GetDirectoryName(fullPath);

        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var fileStreamOutput = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await fileStream.CopyToAsync(fileStreamOutput, cancellationToken);

        _logger.LogInformation("File uploaded to local storage: {StorageKey}", storageKey);
        return storageKey;
    }

    public Task<Stream> DownloadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        var fullPath = GetFullPath(storageKey);

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"File not found: {storageKey}");
        }

        var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult<Stream>(stream);
    }

    public Task<string> GetDownloadUrlAsync(string storageKey, TimeSpan? expiry = null, CancellationToken cancellationToken = default)
    {
        // For local storage, we return a token-based download URL that will be handled by a dedicated endpoint
        var token = GenerateDownloadToken(storageKey, expiry ?? TimeSpan.FromMinutes(5));
        return Task.FromResult($"/api/documents/download/{token}");
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        var fullPath = GetFullPath(storageKey);

        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
            _logger.LogInformation("File deleted from local storage: {StorageKey}", storageKey);
        }

        return Task.CompletedTask;
    }

    public bool Exists(string storageKey)
    {
        var fullPath = GetFullPath(storageKey);
        return File.Exists(fullPath);
    }

    private string GetFullPath(string storageKey)
    {
        // Sanitize the storage key to prevent directory traversal
        var sanitizedKey = storageKey.Replace("..", "").TrimStart('/', '\\');
        return Path.Combine(_options.RootPath, sanitizedKey);
    }

    private string GenerateDownloadToken(string storageKey, TimeSpan expiry)
    {
        var payload = $"{storageKey}|{DateTimeOffset.UtcNow.Add(expiry).ToUnixTimeSeconds()}";
        var bytes = System.Text.Encoding.UTF8.GetBytes(payload);
        return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').Replace("=", "");
    }

    public static bool ValidateDownloadToken(string token, out string storageKey)
    {
        storageKey = string.Empty;

        try
        {
            // Restore base64
            var base64 = token.Replace('-', '+').Replace('_', '/');
            switch (base64.Length % 4)
            {
                case 2: base64 += "=="; break;
                case 3: base64 += "="; break;
            }

            var bytes = Convert.FromBase64String(base64);
            var payload = System.Text.Encoding.UTF8.GetString(bytes);
            var parts = payload.Split('|');

            if (parts.Length != 2)
                return false;

            storageKey = parts[0];
            var expiryUnix = long.Parse(parts[1]);
            var expiry = DateTimeOffset.FromUnixTimeSeconds(expiryUnix);

            if (DateTimeOffset.UtcNow > expiry)
                return false;

            return true;
        }
        catch
        {
            return false;
        }
    }
}