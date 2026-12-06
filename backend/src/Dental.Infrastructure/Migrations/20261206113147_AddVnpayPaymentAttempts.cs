using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dental.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddVnpayPaymentAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VnpayPaymentAttempts",
                columns: table => new
                {
                    Reference = table.Column<Guid>(type: "uuid", nullable: false),
                    InvoiceId = table.Column<int>(type: "integer", nullable: false),
                    CashierId = table.Column<int>(type: "integer", nullable: false),
                    TerminalCode = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,0)", precision: 18, scale: 0, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    GatewayTransactionNo = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VnpayPaymentAttempts", x => x.Reference);
                    table.CheckConstraint("CK_VnpayPaymentAttempts_Amount", "\"Amount\" BETWEEN 5000 AND 9999999999");
                    table.ForeignKey(
                        name: "FK_VnpayPaymentAttempts_Invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalTable: "Invoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VnpayPaymentAttempts_Users_CashierId",
                        column: x => x.CashierId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VnpayPaymentAttempts_CashierId",
                table: "VnpayPaymentAttempts",
                column: "CashierId");

            migrationBuilder.CreateIndex(
                name: "IX_VnpayPaymentAttempts_InvoiceId_Status_ExpiresAt",
                table: "VnpayPaymentAttempts",
                columns: new[] { "InvoiceId", "Status", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_VnpayPaymentAttempts_TerminalCode_GatewayTransactionNo",
                table: "VnpayPaymentAttempts",
                columns: new[] { "TerminalCode", "GatewayTransactionNo" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VnpayPaymentAttempts");
        }
    }
}
