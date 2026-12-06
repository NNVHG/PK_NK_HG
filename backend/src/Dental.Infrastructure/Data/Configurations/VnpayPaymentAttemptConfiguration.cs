using Dental.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dental.Infrastructure.Data.Configurations;

public sealed class VnpayPaymentAttemptConfiguration : IEntityTypeConfiguration<VnpayPaymentAttempt>
{
    public void Configure(EntityTypeBuilder<VnpayPaymentAttempt> builder)
    {
        builder.ToTable("VnpayPaymentAttempts", table =>
        {
            table.HasCheckConstraint("CK_VnpayPaymentAttempts_Amount", "\"Amount\" BETWEEN 5000 AND 9999999999");
        });
        builder.HasKey(attempt => attempt.Reference);
        builder.Property(attempt => attempt.Reference).ValueGeneratedNever();
        builder.Property(attempt => attempt.Amount).HasPrecision(18, 0);
        builder.Property(attempt => attempt.TerminalCode).HasMaxLength(8).IsRequired();
        builder.Property(attempt => attempt.GatewayTransactionNo).HasMaxLength(15);
        builder.HasIndex(attempt => new { attempt.InvoiceId, attempt.Status, attempt.ExpiresAt });
        builder.HasIndex(attempt => new { attempt.TerminalCode, attempt.GatewayTransactionNo }).IsUnique();
        builder.HasOne(attempt => attempt.Invoice).WithMany().HasForeignKey(attempt => attempt.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(attempt => attempt.CashierId).OnDelete(DeleteBehavior.Restrict);
    }
}
