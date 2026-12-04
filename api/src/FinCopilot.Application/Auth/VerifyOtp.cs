using FinCopilot.Application.Abstractions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Auth;

/// <summary>
/// SMS kodunu PIN adımından önce doğrular. Karşılığında kısa ömürlü, tek kullanımlık bir bilet verir;
/// istemci <see cref="VerifyOtpResult.Registered"/>'a göre kayıt, yeni cihaz girişi veya PIN sıfırlamaya geçer.
/// </summary>
public sealed record VerifyOtpCommand(string Phone, Guid ChallengeId, string Code) : IRequest<VerifyOtpResult>;

/// <param name="Registered">Numara kayıtlı mı (telefon sahipliği kanıtlandıktan sonra söylenir).</param>
public sealed record VerifyOtpResult(string VerificationToken, DateTimeOffset ExpiresAt, bool Registered);

public sealed class VerifyOtpValidator : AbstractValidator<VerifyOtpCommand>
{
    public VerifyOtpValidator()
    {
        RuleFor(x => x.Phone).ValidPhone();
        RuleFor(x => x.ChallengeId).NotEmpty();
        RuleFor(x => x.Code).ValidOtpCode();
    }
}

public sealed class VerifyOtpHandler(IAppDbContext db, OtpService otp) : IRequestHandler<VerifyOtpCommand, VerifyOtpResult>
{
    public async Task<VerifyOtpResult> Handle(VerifyOtpCommand request, CancellationToken ct)
    {
        var phone = PhoneNumber.Normalize(request.Phone);
        var (token, expiresAt) = await otp.IssueTicketAsync(request.ChallengeId, phone, request.Code, ct);
        var registered = await db.Users.AnyAsync(u => u.Phone == phone, ct);
        return new VerifyOtpResult(token, expiresAt, registered);
    }
}
