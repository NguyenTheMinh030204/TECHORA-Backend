using FluentValidation;
using Techora.Identity.DTOs;

namespace Techora.Identity.Validators;

public sealed class LoginInitiateRequestValidator : AbstractValidator<LoginInitiateRequest>
{
    public LoginInitiateRequestValidator()
    {
        RuleFor(x => x.Identity)
            .NotEmpty().WithMessage("Vui lòng nhập email hoặc số điện thoại.")
            .MaximumLength(255).WithMessage("Email hoặc số điện thoại quá dài.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Vui lòng nhập mật khẩu.")
            .MaximumLength(200).WithMessage("Mật khẩu vượt quá độ dài cho phép.");
    }
}

public sealed class LoginVerifyOtpRequestValidator : AbstractValidator<LoginVerifyOtpRequest>
{
    public LoginVerifyOtpRequestValidator()
    {
        RuleFor(x => x.SessionToken)
            .NotEmpty().WithMessage("Thiếu mã phiên xác thực OTP.");

        RuleFor(x => x.OtpCode)
            .NotEmpty().WithMessage("Vui lòng nhập mã OTP.")
            .Length(6).WithMessage("Mã OTP phải gồm đúng 6 chữ số.")
            .Matches("^[0-9]{6}$").WithMessage("Mã OTP chỉ được chứa chữ số.");
    }
}
