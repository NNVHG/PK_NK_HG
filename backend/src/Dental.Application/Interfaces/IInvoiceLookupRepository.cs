using Dental.Application.Features.MOD_BIL.DTOs;
namespace Dental.Application.Interfaces;
public interface IInvoiceLookupRepository
{
    Task<InvoiceLookupResponse?> FindByCodeAsync(string normalizedCode, CancellationToken ct = default);
    Task<InvoiceLookupResponse?> FindByPrescriptionCodeAsync(string code, CancellationToken ct = default);
    Task<Dental.Application.Common.PagedResult<DispensingInvoiceRow>> ListForDispensingAsync(bool partial, int page, DateOnly? invoiceDate, CancellationToken ct);
}
