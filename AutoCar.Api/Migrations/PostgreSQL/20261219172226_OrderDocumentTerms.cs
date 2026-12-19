using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoCar.Api.Migrations.PostgreSQL
{
    /// <inheritdoc />
    public partial class OrderDocumentTerms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeliveryDueAt",
                schema: "autocar",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PaymentDueAt",
                schema: "autocar",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WarrantyMonths",
                schema: "autocar",
                table: "Orders",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeliveryDueAt",
                schema: "autocar",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PaymentDueAt",
                schema: "autocar",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "WarrantyMonths",
                schema: "autocar",
                table: "Orders");
        }
    }
}
