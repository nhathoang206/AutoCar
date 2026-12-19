using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoCar.Api.Migrations.PostgreSQL
{
    /// <inheritdoc />
    public partial class SeparateOrderDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Invoices",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    Number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, collation: "und-x-icu"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CustomerName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "und-x-icu"),
                    CustomerEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true, collation: "und-x-icu"),
                    CustomerPhone = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu"),
                    CustomerAddress = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "und-x-icu"),
                    Total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PaidAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    OrderStatus = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, collation: "und-x-icu"),
                    PaymentStatus = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, collation: "und-x-icu"),
                    Note = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invoices", x => x.Id);
                    table.CheckConstraint("CK_Invoice_Total", "\"Total\" >= 0 AND \"PaidAmount\" >= 0");
                    table.ForeignKey(
                        name: "FK_Invoices_Orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "autocar",
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseContracts",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    Number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, collation: "und-x-icu"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CustomerName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "und-x-icu"),
                    CustomerEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true, collation: "und-x-icu"),
                    CustomerPhone = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu"),
                    CustomerAddress = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "und-x-icu"),
                    Total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, collation: "und-x-icu"),
                    PaymentDueAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DeliveryDueAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    WarrantyMonths = table.Column<int>(type: "integer", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    WarrantyEndsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Note = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseContracts", x => x.Id);
                    table.CheckConstraint("CK_Contract_Warranty", "\"WarrantyMonths\" IS NULL OR \"WarrantyMonths\" BETWEEN 0 AND 120");
                    table.ForeignKey(
                        name: "FK_PurchaseContracts_Orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "autocar",
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InvoiceItems",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    InvoiceId = table.Column<int>(type: "integer", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, collation: "und-x-icu"),
                    Name = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false, collation: "und-x-icu"),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InvoiceItems_Invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalSchema: "autocar",
                        principalTable: "Invoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseContractItems",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    PurchaseContractId = table.Column<int>(type: "integer", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, collation: "und-x-icu"),
                    Name = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false, collation: "und-x-icu"),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseContractItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseContractItems_PurchaseContracts_PurchaseContractId",
                        column: x => x.PurchaseContractId,
                        principalSchema: "autocar",
                        principalTable: "PurchaseContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceItems_InvoiceId",
                schema: "autocar",
                table: "InvoiceItems",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_Number",
                schema: "autocar",
                table: "Invoices",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_OrderId",
                schema: "autocar",
                table: "Invoices",
                column: "OrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseContractItems_PurchaseContractId",
                schema: "autocar",
                table: "PurchaseContractItems",
                column: "PurchaseContractId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseContracts_Number",
                schema: "autocar",
                table: "PurchaseContracts",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseContracts_OrderId",
                schema: "autocar",
                table: "PurchaseContracts",
                column: "OrderId",
                unique: true);
            migrationBuilder.Sql(AutoCar.Api.Data.PurchaseDocumentBackfill.Sql(postgres:true));
            migrationBuilder.Sql(AutoCar.Api.Data.PurchaseDocumentBackfill.PostgresSecurity);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvoiceItems",
                schema: "autocar");

            migrationBuilder.DropTable(
                name: "PurchaseContractItems",
                schema: "autocar");

            migrationBuilder.DropTable(
                name: "Invoices",
                schema: "autocar");

            migrationBuilder.DropTable(
                name: "PurchaseContracts",
                schema: "autocar");
        }
    }
}
