namespace Dental.Domain.Entities;

public enum VnpayAttemptStatus { Pending, Failed, Paid, NeedsReview }

public sealed class VnpayPaymentAttempt
{
    public const string Method = "VNPAY";
    public const string InstallmentSource = "VNPAY_INSTALLMENT";
    public Guid Reference { get; set; }
    public int InvoiceId { get; set; }
    public int CashierId { get; set; }
    public string TerminalCode { get; set; } = "";
    public decimal Amount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public VnpayAttemptStatus Status { get; set; }
    public string? GatewayTransactionNo { get; set; }
    public Invoice Invoice { get; set; } = null!;
}
