using Microsoft.AspNetCore.Identity;

namespace WealthFlow.API.Data.Entities;

public class ApplicationUser : IdentityUser<Guid>
{
    public bool RequiresEmailVerification { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }

    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
    public CustomerProfile? CustomerProfile { get; set; }
    public ICollection<SupportTicket> SupportTickets { get; set; } = new List<SupportTicket>();
}
