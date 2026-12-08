using System.ComponentModel.DataAnnotations;

namespace WealthFlow.API.Modules.Identity.DTOs;

public record EmailVerificationPending(Guid ChallengeId, bool EmailSent);
public record OtpDelivery(bool EmailSent);
public record VerificationChallengeRequest(Guid ChallengeId);
public record VerifyEmailRequest(Guid ChallengeId, [RegularExpression("^[0-9]{6}$"), Required] string Code);
public record SubmitWithOtpRequest([RegularExpression("^[0-9]{6}$"), Required] string Code);
