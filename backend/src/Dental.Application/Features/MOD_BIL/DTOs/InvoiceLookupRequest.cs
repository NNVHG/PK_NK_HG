namespace Dental.Application.Features.MOD_BIL.DTOs;
public sealed class InvoiceLookupRequest { public string? Code { get; set; } }
public sealed record InvoicePrescriptionSummary(int Id, int VisitId, int Version);
public sealed record DispensingInvoiceRow(int InvoiceId, string InvoiceCode, string PatientName, string PrescriptionCode,
    decimal RemainingAmount, DateTime? DispensedAt, DateTime CreatedAt, IReadOnlyList<DispensingMedicineRow> Medicines);
public sealed record DispensingMedicineRow(int Id, string Name, string? Strength, int Quantity, string Unit);
public sealed record InvoiceLookupResponse(int InvoiceId, string InvoiceCode, int Status, decimal TotalAmount,
    decimal PaidAmount, decimal RemainingAmount, string PatientCode, string PatientName, DateTime CreatedAt)
{
    public IReadOnlyList<InvoicePortalItemResponse>? Items { get; init; }
    public decimal DiscountAmount { get; init; }
    public InvoicePrescriptionSummary? Prescription { get; init; }
}
