using System.Globalization;
using Dental.Application.Common;
using Dental.Application.Features.MOD_BIL.DTOs;
using Dental.Application.Interfaces;
using Dental.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Dental.Domain.Enums;
using Dental.Domain.Entities;
namespace Dental.Infrastructure.Repositories;
public sealed class InvoiceLookupRepository(DentalDbContext db) : IInvoiceLookupRepository
{
    public Task<InvoiceLookupResponse?> FindByCodeAsync(string normalizedCode, CancellationToken ct = default)
        => FindAsync(db.Invoices.Where(i => i.InvoiceCode == normalizedCode), ct);

    public Task<InvoiceLookupResponse?> FindByPrescriptionCodeAsync(string code, CancellationToken ct = default)
        => FindAsync(from p in db.Prescriptions
            join i in db.Invoices on p.InvoiceId equals (int?)i.Id
            where p.PrescriptionCode == code && !p.IsCancelled && p.VisitId == i.VisitId
            select i, ct);

    public async Task<PagedResult<DispensingInvoiceRow>> ListForDispensingAsync(bool partial, int page, DateOnly? invoiceDate, CancellationToken ct)
    {
        const int pageSize = 5;
        var query = from p in db.Prescriptions.AsNoTracking()
            join i in db.Invoices on p.InvoiceId equals (int?)i.Id
            where !p.IsCancelled && p.VisitId == i.VisitId &&
                (partial
                    ? i.PaidAmount > 0 && i.PaidAmount < i.TotalAmount - i.DiscountAmount &&
                        (i.Status == InvoiceStatus.PartiallyPaid || i.Status == InvoiceStatus.PartiallyRefunded)
                    : i.PaidAmount == i.TotalAmount - i.DiscountAmount &&
                        (i.Status == InvoiceStatus.Paid || i.Status == InvoiceStatus.PartiallyRefunded))
            select new { Invoice = i, Prescription = p };

        if (invoiceDate is DateOnly date)
        {
            var dayStart = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)).UtcDateTime;
            var dayEnd = dayStart.AddDays(1);
            query = query.Where(row => row.Invoice.CreatedAt >= dayStart && row.Invoice.CreatedAt < dayEnd);
        }

        var count = await query.CountAsync(ct);
        var lastPage = Math.Max(1, (int)Math.Ceiling((double)count / pageSize));
        page = Math.Min(page, lastPage);
        var rows = await query
            .OrderByDescending(row => row.Invoice.CreatedAt).ThenByDescending(row => row.Invoice.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(row => new DispensingInvoiceRow(row.Invoice.Id, row.Invoice.InvoiceCode, row.Invoice.Visit.Patient.FullName,
                row.Prescription.PrescriptionCode, row.Invoice.TotalAmount - row.Invoice.DiscountAmount - row.Invoice.PaidAmount,
                row.Prescription.DispensedAt, row.Invoice.CreatedAt,
                row.Prescription.Items.OrderBy(item => item.Id)
                    .Select(item => new DispensingMedicineRow(item.Id, item.MedicineName, item.Strength, item.Quantity, item.Unit))
                    .ToList()))
            .ToListAsync(ct);
        return PagedResult<DispensingInvoiceRow>.Create(rows, count, page, pageSize);
    }

    private async Task<InvoiceLookupResponse?> FindAsync(IQueryable<Invoice> invoices, CancellationToken ct)
    {
        var row = await invoices.AsNoTracking()
            .Select(i => new { i.Id, i.InvoiceCode, Status = (int)i.Status, i.TotalAmount, i.DiscountAmount, i.PaidAmount, i.CreatedAt,
                i.Visit.Patient.PatientNumber, PatientName = i.Visit.Patient.FullName,
                Prescription = db.Prescriptions
                    .Where(p => p.InvoiceId == i.Id && p.VisitId == i.VisitId && !p.IsCancelled)
                    .Select(p => new InvoicePrescriptionSummary(p.Id, p.VisitId, p.Version)).FirstOrDefault(),
                Items = i.Items.OrderBy(item => item.Id).Select(item => new InvoicePortalItemResponse(
                    item.Id, item.Code, item.Name, item.Quantity, item.UnitPrice, item.TotalAmount) { ItemType = item.ItemType }).ToList() }).SingleOrDefaultAsync(ct);
        return row is null ? null : new(row.Id, row.InvoiceCode, row.Status, row.TotalAmount, row.PaidAmount,
            row.TotalAmount - row.DiscountAmount - row.PaidAmount, "BN" + row.PatientNumber.ToString("D6", CultureInfo.InvariantCulture), row.PatientName, row.CreatedAt)
        {
            Items = row.Items,
            DiscountAmount = row.DiscountAmount,
            Prescription = row.Prescription
        };
    }
}
