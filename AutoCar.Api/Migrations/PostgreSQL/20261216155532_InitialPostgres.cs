using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AutoCar.Api.Migrations.PostgreSQL
{
    /// <inheritdoc />
    public partial class InitialPostgres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "autocar");

            migrationBuilder.CreateTable(
                name: "AspNetRoles",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false, collation: "und-x-icu"),
                    Name = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu"),
                    NormalizedName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true, collation: "und-x-icu"),
                    ConcurrencyStamp = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUsers",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false, collation: "und-x-icu"),
                    FullName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "und-x-icu"),
                    Address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true, collation: "und-x-icu"),
                    UserName = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu"),
                    NormalizedUserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true, collation: "und-x-icu"),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true, collation: "und-x-icu"),
                    NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true, collation: "und-x-icu"),
                    EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    PasswordHash = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu"),
                    SecurityStamp = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu"),
                    ConcurrencyStamp = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu"),
                    PhoneNumber = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu"),
                    PhoneNumberConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    AccessFailedCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUsers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Brands",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false, collation: "und-x-icu"),
                    LogoUrl = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu"),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Brands", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Contacts",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Email = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Message = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Contacts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Promotions",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Title = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Description = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    StartsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Promotions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserRoles",
                schema: "autocar",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "character varying(450)", nullable: false, collation: "und-x-icu"),
                    RoleId = table.Column<string>(type: "character varying(450)", nullable: false, collation: "und-x-icu")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "autocar",
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "autocar",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ActorId = table.Column<string>(type: "character varying(450)", nullable: false, collation: "und-x-icu"),
                    Action = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Resource = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AuditLogs_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalSchema: "autocar",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Notifications",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "character varying(450)", nullable: false, collation: "und-x-icu"),
                    Message = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    IsRead = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Notifications_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "autocar",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Orders",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "character varying(450)", nullable: false, collation: "und-x-icu"),
                    AssignedSalesId = table.Column<string>(type: "character varying(450)", nullable: true, collation: "und-x-icu"),
                    Status = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    PaymentStatus = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Note = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: false, defaultValueSql: "decode(md5(random()::text || clock_timestamp()::text), 'hex')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Orders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Orders_AspNetUsers_AssignedSalesId",
                        column: x => x.AssignedSalesId,
                        principalSchema: "autocar",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Orders_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "autocar",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RefreshSessions",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "character varying(450)", nullable: false, collation: "und-x-icu"),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, collation: "und-x-icu"),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Revoked = table.Column<bool>(type: "boolean", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: false, defaultValueSql: "decode(md5(random()::text || clock_timestamp()::text), 'hex')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefreshSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RefreshSessions_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "autocar",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CarModels",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BrandId = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "und-x-icu")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CarModels", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CarModels_Brands_BrandId",
                        column: x => x.BrandId,
                        principalSchema: "autocar",
                        principalTable: "Brands",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrderHistories",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    ActorId = table.Column<string>(type: "character varying(450)", nullable: false, collation: "und-x-icu"),
                    Note = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu"),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderHistories_AspNetUsers_ActorId",
                        column: x => x.ActorId,
                        principalSchema: "autocar",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrderHistories_Orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "autocar",
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Payments",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "und-x-icu"),
                    ConfirmedById = table.Column<string>(type: "character varying(450)", nullable: false, collation: "und-x-icu"),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payments", x => x.Id);
                    table.CheckConstraint("CK_Payment_Amount", "\"Amount\" > 0");
                    table.ForeignKey(
                        name: "FK_Payments_AspNetUsers_ConfirmedById",
                        column: x => x.ConfirmedById,
                        principalSchema: "autocar",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Payments_Orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "autocar",
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CarVariants",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CarModelId = table.Column<int>(type: "integer", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, collation: "und-x-icu"),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false, collation: "und-x-icu"),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    Price = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Seats = table.Column<int>(type: "integer", nullable: false),
                    Fuel = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Transmission = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    BodyStyle = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Origin = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Engine = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Power = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Torque = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Drivetrain = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Colors = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Dimensions = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Consumption = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Description = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    IsFeatured = table.Column<bool>(type: "boolean", nullable: false),
                    IsVisible = table.Column<bool>(type: "boolean", nullable: false),
                    Views = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: false, defaultValueSql: "decode(md5(random()::text || clock_timestamp()::text), 'hex')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CarVariants", x => x.Id);
                    table.CheckConstraint("CK_Car_Price", "\"Price\" >= 0");
                    table.ForeignKey(
                        name: "FK_CarVariants_CarModels_CarModelId",
                        column: x => x.CarModelId,
                        principalSchema: "autocar",
                        principalTable: "CarModels",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CarImages",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CarVariantId = table.Column<int>(type: "integer", nullable: false),
                    Url = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CarImages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CarImages_CarVariants_CarVariantId",
                        column: x => x.CarVariantId,
                        principalSchema: "autocar",
                        principalTable: "CarVariants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CarInventories",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CarVariantId = table.Column<int>(type: "integer", nullable: false),
                    Stock = table.Column<int>(type: "integer", nullable: false),
                    Sold = table.Column<int>(type: "integer", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: false, defaultValueSql: "decode(md5(random()::text || clock_timestamp()::text), 'hex')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CarInventories", x => x.Id);
                    table.CheckConstraint("CK_Inventory_Sold", "\"Sold\" >= 0");
                    table.CheckConstraint("CK_Inventory_Stock", "\"Stock\" >= 0");
                    table.ForeignKey(
                        name: "FK_CarInventories_CarVariants_CarVariantId",
                        column: x => x.CarVariantId,
                        principalSchema: "autocar",
                        principalTable: "CarVariants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Favorites",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "character varying(450)", nullable: false, collation: "und-x-icu"),
                    CarVariantId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Favorites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Favorites_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "autocar",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Favorites_CarVariants_CarVariantId",
                        column: x => x.CarVariantId,
                        principalSchema: "autocar",
                        principalTable: "CarVariants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrderItems",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    CarVariantId = table.Column<int>(type: "integer", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderItems", x => x.Id);
                    table.CheckConstraint("CK_OrderItem_Price", "\"UnitPrice\" >= 0");
                    table.CheckConstraint("CK_OrderItem_Quantity", "\"Quantity\" > 0");
                    table.ForeignKey(
                        name: "FK_OrderItems_CarVariants_CarVariantId",
                        column: x => x.CarVariantId,
                        principalSchema: "autocar",
                        principalTable: "CarVariants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrderItems_Orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "autocar",
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QuoteRequests",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "character varying(450)", nullable: false, collation: "und-x-icu"),
                    CarVariantId = table.Column<int>(type: "integer", nullable: false),
                    AssignedSalesId = table.Column<string>(type: "character varying(450)", nullable: true, collation: "und-x-icu"),
                    Phone = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Message = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu"),
                    Status = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Response = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuoteRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QuoteRequests_AspNetUsers_AssignedSalesId",
                        column: x => x.AssignedSalesId,
                        principalSchema: "autocar",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QuoteRequests_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "autocar",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QuoteRequests_CarVariants_CarVariantId",
                        column: x => x.CarVariantId,
                        principalSchema: "autocar",
                        principalTable: "CarVariants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Reviews",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CarVariantId = table.Column<int>(type: "integer", nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", nullable: false, collation: "und-x-icu"),
                    Rating = table.Column<int>(type: "integer", nullable: false),
                    Comment = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reviews", x => x.Id);
                    table.CheckConstraint("CK_Review_Rating", "\"Rating\" BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_Reviews_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "autocar",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reviews_CarVariants_CarVariantId",
                        column: x => x.CarVariantId,
                        principalSchema: "autocar",
                        principalTable: "CarVariants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TestDriveBookings",
                schema: "autocar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "character varying(450)", nullable: false, collation: "und-x-icu"),
                    CarVariantId = table.Column<int>(type: "integer", nullable: false),
                    AssignedSalesId = table.Column<string>(type: "character varying(450)", nullable: true, collation: "und-x-icu"),
                    ScheduledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Phone = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu"),
                    Note = table.Column<string>(type: "text", nullable: true, collation: "und-x-icu"),
                    Status = table.Column<string>(type: "text", nullable: false, collation: "und-x-icu")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestDriveBookings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TestDriveBookings_AspNetUsers_AssignedSalesId",
                        column: x => x.AssignedSalesId,
                        principalSchema: "autocar",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TestDriveBookings_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "autocar",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TestDriveBookings_CarVariants_CarVariantId",
                        column: x => x.CarVariantId,
                        principalSchema: "autocar",
                        principalTable: "CarVariants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoles_NormalizedName",
                schema: "autocar",
                table: "AspNetRoles",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserRoles_RoleId",
                schema: "autocar",
                table: "AspNetUserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_Email",
                schema: "autocar",
                table: "AspNetUsers",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_NormalizedUserName",
                schema: "autocar",
                table: "AspNetUsers",
                column: "NormalizedUserName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_ActorId",
                schema: "autocar",
                table: "AuditLogs",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_Brands_Name",
                schema: "autocar",
                table: "Brands",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CarImages_CarVariantId",
                schema: "autocar",
                table: "CarImages",
                column: "CarVariantId");

            migrationBuilder.CreateIndex(
                name: "IX_CarInventories_CarVariantId",
                schema: "autocar",
                table: "CarInventories",
                column: "CarVariantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CarModels_BrandId_Name",
                schema: "autocar",
                table: "CarModels",
                columns: new[] { "BrandId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CarVariants_CarModelId",
                schema: "autocar",
                table: "CarVariants",
                column: "CarModelId");

            migrationBuilder.CreateIndex(
                name: "IX_CarVariants_Code",
                schema: "autocar",
                table: "CarVariants",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CarVariants_IsVisible_Price",
                schema: "autocar",
                table: "CarVariants",
                columns: new[] { "IsVisible", "Price" });

            migrationBuilder.CreateIndex(
                name: "IX_CarVariants_Year_BodyStyle",
                schema: "autocar",
                table: "CarVariants",
                columns: new[] { "Year", "BodyStyle" });

            migrationBuilder.CreateIndex(
                name: "IX_Favorites_CarVariantId",
                schema: "autocar",
                table: "Favorites",
                column: "CarVariantId");

            migrationBuilder.CreateIndex(
                name: "IX_Favorites_UserId_CarVariantId",
                schema: "autocar",
                table: "Favorites",
                columns: new[] { "UserId", "CarVariantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_UserId",
                schema: "autocar",
                table: "Notifications",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderHistories_ActorId",
                schema: "autocar",
                table: "OrderHistories",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderHistories_OrderId",
                schema: "autocar",
                table: "OrderHistories",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderItems_CarVariantId",
                schema: "autocar",
                table: "OrderItems",
                column: "CarVariantId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderItems_OrderId",
                schema: "autocar",
                table: "OrderItems",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_AssignedSalesId",
                schema: "autocar",
                table: "Orders",
                column: "AssignedSalesId");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_Status_CreatedAt",
                schema: "autocar",
                table: "Orders",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_UserId",
                schema: "autocar",
                table: "Orders",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_ConfirmedById",
                schema: "autocar",
                table: "Payments",
                column: "ConfirmedById");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_OrderId",
                schema: "autocar",
                table: "Payments",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_Reference",
                schema: "autocar",
                table: "Payments",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuoteRequests_AssignedSalesId",
                schema: "autocar",
                table: "QuoteRequests",
                column: "AssignedSalesId");

            migrationBuilder.CreateIndex(
                name: "IX_QuoteRequests_CarVariantId",
                schema: "autocar",
                table: "QuoteRequests",
                column: "CarVariantId");

            migrationBuilder.CreateIndex(
                name: "IX_QuoteRequests_UserId",
                schema: "autocar",
                table: "QuoteRequests",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshSessions_TokenHash",
                schema: "autocar",
                table: "RefreshSessions",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshSessions_UserId",
                schema: "autocar",
                table: "RefreshSessions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_CarVariantId",
                schema: "autocar",
                table: "Reviews",
                column: "CarVariantId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_UserId_CarVariantId",
                schema: "autocar",
                table: "Reviews",
                columns: new[] { "UserId", "CarVariantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TestDriveBookings_AssignedSalesId_ScheduledAt",
                schema: "autocar",
                table: "TestDriveBookings",
                columns: new[] { "AssignedSalesId", "ScheduledAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TestDriveBookings_CarVariantId",
                schema: "autocar",
                table: "TestDriveBookings",
                column: "CarVariantId");

            migrationBuilder.CreateIndex(
                name: "IX_TestDriveBookings_UserId",
                schema: "autocar",
                table: "TestDriveBookings",
                column: "UserId");
            migrationBuilder.Sql(AutoCar.Api.Data.PostgresInfrastructure.Sql);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new InvalidOperationException("Automatic Cloud rollback is disabled to protect data. Switch the provider back to SQL Server or prepare an explicitly reviewed PostgreSQL rollback.");
        }
    }
}
