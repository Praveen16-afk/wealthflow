namespace WealthFlow.API.Modules.Documents.Configuration;

public class LocalStorageOptions
{
    public const string SectionName = "Storage:Local";

    public string RootPath { get; set; } = Path.Combine(AppContext.BaseDirectory, "storage", "kyc-documents");
}