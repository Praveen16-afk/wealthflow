namespace WealthFlow.API.Modules.Documents.Enums;

public enum DocumentType
{
    GovernmentId = 1,
    AddressProof = 2,
    IncomeProof = 3,
    Other = 4
}

public static class DocumentTypeExtensions
{
    public static string ToDisplayString(this DocumentType type) => type switch
    {
        DocumentType.GovernmentId => "Government ID",
        DocumentType.AddressProof => "Address Proof",
        DocumentType.IncomeProof => "Income Proof",
        DocumentType.Other => "Other Supporting Document",
        _ => type.ToString()
    };
}