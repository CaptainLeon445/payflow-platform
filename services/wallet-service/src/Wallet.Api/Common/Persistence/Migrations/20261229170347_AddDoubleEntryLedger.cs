using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Wallet.Api.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDoubleEntryLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_wallets_balance_non_negative",
                table: "wallets");

            migrationBuilder.AlterColumn<string>(
                name: "OwnerId",
                table: "wallets",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.AddColumn<string>(
                name: "AccountType",
                table: "wallets",
                type: "text",
                nullable: false,
                defaultValue: "UserWallet");

            migrationBuilder.AddColumn<long>(
                name: "Holds",
                table: "wallets",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "SystemName",
                table: "wallets",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "JournalEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "text", nullable: false),
                    Reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    ModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JournalEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LedgerLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WalletAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    JournalEntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    EntryDirection = table.Column<string>(type: "text", nullable: false),
                    Amount = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    ModifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LedgerLines", x => x.Id);
                    table.CheckConstraint("CK_ledger_amount_non_negative", "\"Amount\" > 0");
                    table.ForeignKey(
                        name: "FK_LedgerLines_JournalEntries_JournalEntryId",
                        column: x => x.JournalEntryId,
                        principalTable: "JournalEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LedgerLines_wallets_WalletAccountId",
                        column: x => x.WalletAccountId,
                        principalTable: "wallets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "wallets",
                columns: new[] { "Id", "AccountType", "Balance", "CreatedAt", "Currency", "Holds", "ModifiedAt", "OwnerId", "SystemName" },
                values: new object[,]
                {
                    { new Guid("11111111-1111-1111-1111-111111111111"), "System", 0L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "NGN", 0L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Funding" },
                    { new Guid("22222222-2222-2222-2222-222222222222"), "System", 0L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "USD", 0L, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "Funding" }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_wallets_balance_non_negative",
                table: "wallets",
                sql: "\"AccountType\" = 'System' OR \"Balance\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_JournalEntries_Reference",
                table: "JournalEntries",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LedgerLines_JournalEntryId",
                table: "LedgerLines",
                column: "JournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_LedgerLines_WalletAccountId_CreatedAt",
                table: "LedgerLines",
                columns: new[] { "WalletAccountId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LedgerLines");

            migrationBuilder.DropTable(
                name: "JournalEntries");

            migrationBuilder.DropCheckConstraint(
                name: "CK_wallets_balance_non_negative",
                table: "wallets");

            migrationBuilder.DeleteData(
                table: "wallets",
                keyColumn: "Id",
                keyValue: new Guid("11111111-1111-1111-1111-111111111111"));

            migrationBuilder.DeleteData(
                table: "wallets",
                keyColumn: "Id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222222"));

            migrationBuilder.DropColumn(
                name: "AccountType",
                table: "wallets");

            migrationBuilder.DropColumn(
                name: "Holds",
                table: "wallets");

            migrationBuilder.DropColumn(
                name: "SystemName",
                table: "wallets");

            migrationBuilder.AlterColumn<string>(
                name: "OwnerId",
                table: "wallets",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_wallets_balance_non_negative",
                table: "wallets",
                sql: "\"Balance\" >= 0");
        }
    }
}
