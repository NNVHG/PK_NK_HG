using Dental.Application.Features.Appointments.DTOs;
using FluentValidation;
using Dental.Domain.Constants;

namespace Dental.Application.Features.Appointments.Validators;

public sealed class AppointmentQueryRequestValidator : AbstractValidator<AppointmentQueryRequest>
{
    public AppointmentQueryRequestValidator()
    {
        RuleFor(x => x.Page)
            .InclusiveBetween(1, 1_000_000)
            .WithMessage("Trang phải lớn hơn hoặc bằng 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100)
            .WithMessage("Số lượng mỗi trang phải từ 1 đến 100.");
        RuleFor(x => x.PatientId).GreaterThan(0).When(x => x.PatientId.HasValue);
        RuleFor(x => x.Status).Must(status => string.IsNullOrEmpty(status) || AppointmentStatuses.All.Contains(status))
            .WithMessage("Trạng thái lịch hẹn không hợp lệ.");
        RuleFor(x => x)
            .Must(x => !x.Date.HasValue || (!x.FromDate.HasValue && !x.ToDate.HasValue))
            .WithMessage("Không truyền đồng thời ngày cụ thể và khoảng ngày.");
        RuleFor(x => x.ToDate)
            .GreaterThanOrEqualTo(x => x.FromDate!.Value)
            .When(x => x.FromDate.HasValue && x.ToDate.HasValue)
            .WithMessage("Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu.");
    }
}
