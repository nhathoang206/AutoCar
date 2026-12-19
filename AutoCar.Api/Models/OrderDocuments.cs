using System.ComponentModel.DataAnnotations;

namespace AutoCar.Api.Models;

public class Invoice : Entity
{
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    [MaxLength(32)] public string Number { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    [MaxLength(100)] public string CustomerName { get; set; } = "";
    [MaxLength(256)] public string? CustomerEmail { get; set; }
    public string? CustomerPhone { get; set; }
    [MaxLength(300)] public string? CustomerAddress { get; set; }
    public decimal Total { get; set; }
    public decimal PaidAmount { get; set; }
    [MaxLength(32)] public string OrderStatus { get; set; } = "Pending";
    [MaxLength(32)] public string PaymentStatus { get; set; } = "Unpaid";
    public string? Note { get; set; }
    public List<InvoiceItem> Items { get; set; } = [];
}

public class InvoiceItem : Entity
{
    public int InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;
    [MaxLength(50)] public string Code { get; set; } = "";
    [MaxLength(320)] public string Name { get; set; } = "";
    public int Year { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public class PurchaseContract : Entity
{
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    [MaxLength(32)] public string Number { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    [MaxLength(100)] public string CustomerName { get; set; } = "";
    [MaxLength(256)] public string? CustomerEmail { get; set; }
    public string? CustomerPhone { get; set; }
    [MaxLength(300)] public string? CustomerAddress { get; set; }
    public decimal Total { get; set; }
    [MaxLength(32)] public string Status { get; set; } = "Pending";
    public DateTimeOffset? PaymentDueAt { get; set; }
    public DateTimeOffset? DeliveryDueAt { get; set; }
    public int? WarrantyMonths { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? WarrantyEndsAt { get; set; }
    public string? Note { get; set; }
    public List<PurchaseContractItem> Items { get; set; } = [];
}

public class PurchaseContractItem : Entity
{
    public int PurchaseContractId { get; set; }
    public PurchaseContract PurchaseContract { get; set; } = null!;
    [MaxLength(50)] public string Code { get; set; } = "";
    [MaxLength(320)] public string Name { get; set; } = "";
    public int Year { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}
