using FluentValidation;
using Techora.Ordering.DTOs;

namespace Techora.Ordering.Validators;

public sealed class CreateOrderRequestValidator : AbstractValidator<CreateOrderRequest>
{
    private static readonly string[] AllowedPaymentMethods = ["COD", "BANK_TRANSFER", "VNPAY", "MOMO"];

    public CreateOrderRequestValidator()
    {
        RuleFor(x => x.RecipientName)
            .NotEmpty().WithMessage("Tên người nhận không được để trống.")
            .MaximumLength(150).WithMessage("Tên người nhận tối đa 150 ký tự.");

        RuleFor(x => x.RecipientPhone)
            .NotEmpty().WithMessage("Số điện thoại người nhận không được để trống.")
            .MaximumLength(30).WithMessage("Số điện thoại người nhận không hợp lệ.");

        RuleFor(x => x.ShippingAddress)
            .NotEmpty().WithMessage("Địa chỉ nhận hàng không được để trống.")
            .MaximumLength(500).WithMessage("Địa chỉ nhận hàng quá dài.");

        RuleFor(x => x.PaymentMethod)
            .Must(m => string.IsNullOrWhiteSpace(m) || AllowedPaymentMethods.Contains(m.Trim().ToUpperInvariant()))
            .WithMessage("Phương thức thanh toán không được hỗ trợ.");

        RuleFor(x => x.Items)
            .NotNull().WithMessage("Danh sách sản phẩm không được để trống.")
            .Must(items => items is { Count: > 0 }).WithMessage("Danh sách sản phẩm không được để trống.");

        RuleForEach(x => x.Items!).ChildRules(item =>
        {
            item.RuleFor(i => i.VariantId)
                .NotNull().WithMessage("Mã biến thể (variantId) không được để trống.")
                .GreaterThan(0).WithMessage("Mã biến thể (variantId) phải lớn hơn 0.");

            item.RuleFor(i => i.Quantity)
                .NotNull().WithMessage("Số lượng không được để trống.")
                .InclusiveBetween(1, 1000).WithMessage("Số lượng phải nằm trong khoảng từ 1 đến 1000.");
        });
    }
}
