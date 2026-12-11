using Microsoft.AspNetCore.Http;
using WealthFlow.API.Modules.Documents.DTOs;
using WealthFlow.API.Modules.Documents.Enums;
using WealthFlow.API.Modules.Documents.Validators;
using Xunit;

public class DocumentValidationTests
{
    [Theory]
    [InlineData("application/pdf", "255044462D312E34", true)]
    [InlineData("image/png", "89504E470D0A1A0A", true)]
    [InlineData("image/jpeg", "FFD8FFE0", true)]
    [InlineData("image/jpg", "FFD8FFE0", true)]
    [InlineData("image/png", "FFD8FFE0", false)]
    [InlineData("image/png", "89504E47", false)]
    [InlineData("application/pdf", "", false)]
    [InlineData("text/plain", "255044462D312E34", false)]
    public async Task ChecksDeclaredTypeAgainstFileHeader(string contentType, string header, bool accepted)
    {
        using var stream = new MemoryStream(Convert.FromHexString(header));
        var file = new FormFile(stream, 0, stream.Length, "file", "demo")
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
        var request = new UploadDocumentRequest(Guid.NewGuid(), DocumentType.AddressProof, file);
        var result = await new UploadDocumentRequestValidator().ValidateAsync(request);
        Assert.Equal(accepted, result.IsValid);
    }
}
