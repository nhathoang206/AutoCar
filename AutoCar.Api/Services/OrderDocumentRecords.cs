using AutoCar.Api.Data;
using AutoCar.Api.Models;
using AutoCar.Shared.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AutoCar.Api.Services;

public static class OrderDocumentRecords
{
    // Called inside the order write transaction, before its final SaveChanges.
    public static async Task Synchronize(AppDbContext db,Order order)
    {
        var invoice=await db.Invoices.SingleOrDefaultAsync(x=>x.OrderId==order.Id);
        var contract=await db.PurchaseContracts.SingleOrDefaultAsync(x=>x.OrderId==order.Id);
        if(invoice==null||contract==null)
        {
            var customer=await db.Users.SingleAsync(x=>x.Id==order.UserId);
            var items=await db.OrderItems.Where(x=>x.OrderId==order.Id)
                .Include(x=>x.CarVariant.CarModel.Brand).OrderBy(x=>x.Id).ToListAsync();
            static string Name(OrderItem item)=>item.CarVariant.CarModel.Brand.Name+" "+item.CarVariant.CarModel.Name+" "+item.CarVariant.Name;
            if(invoice==null)
            {
                invoice=new() { Id=order.Id,OrderId=order.Id,Number=$"HD-{order.Id:D6}",CreatedAt=order.CreatedAt,
                    CustomerName=customer.FullName,CustomerEmail=customer.Email,CustomerPhone=customer.PhoneNumber,
                    CustomerAddress=customer.Address,Note=order.Note,
                    Items=items.Select(x=>new InvoiceItem { Id=x.Id,Code=x.CarVariant.Code,Name=Name(x),
                        Year=x.CarVariant.Year,Quantity=x.Quantity,UnitPrice=x.UnitPrice }).ToList() };
                db.Invoices.Add(invoice);
            }
            if(contract==null)
            {
                contract=new() { Id=order.Id,OrderId=order.Id,Number=$"HDMX-{order.Id:D6}",CreatedAt=order.CreatedAt,
                    CustomerName=customer.FullName,CustomerEmail=customer.Email,CustomerPhone=customer.PhoneNumber,
                    CustomerAddress=customer.Address,Note=order.Note,
                    Items=items.Select(x=>new PurchaseContractItem { Id=x.Id,Code=x.CarVariant.Code,Name=Name(x),
                        Year=x.CarVariant.Year,Quantity=x.Quantity,UnitPrice=x.UnitPrice }).ToList() };
                db.PurchaseContracts.Add(contract);
            }
        }
        await db.Entry(order).Collection(x=>x.Payments).LoadAsync();
        invoice.Total=order.Total;invoice.PaidAmount=order.Payments.Sum(x=>x.Amount);
        invoice.OrderStatus=order.Status;invoice.PaymentStatus=order.PaymentStatus;
        contract.Total=order.Total;contract.Status=order.Status;
        contract.PaymentDueAt=order.PaymentDueAt;contract.DeliveryDueAt=order.DeliveryDueAt;
        contract.WarrantyMonths=order.WarrantyMonths;contract.CompletedAt=order.CompletedAt;
        contract.WarrantyEndsAt=order.CompletedAt.HasValue&&order.WarrantyMonths.HasValue
            ?order.CompletedAt.Value.AddMonths(order.WarrantyMonths.Value):null;
    }

    public static async Task BackfillMissing(AppDbContext db)
    {
        var orders=await db.Orders.Where(o=>!db.Invoices.Any(i=>i.OrderId==o.Id)
            ||!db.PurchaseContracts.Any(c=>c.OrderId==o.Id)).ToListAsync();
        foreach(var order in orders)await Synchronize(db,order);
        if(orders.Count>0)await db.SaveChangesAsync();
    }

    public static async Task<OrderDocumentDto> Read(AppDbContext db,Order order,bool useInvoice=false)
    {
        var invoice=await db.Invoices.AsNoTracking().Include(x=>x.Items).SingleOrDefaultAsync(x=>x.OrderId==order.Id);
        var contract=await db.PurchaseContracts.AsNoTracking().Include(x=>x.Items).SingleOrDefaultAsync(x=>x.OrderId==order.Id);
        if(invoice==null||contract==null)throw new BusinessException(409,"Chứng từ của đơn chưa được khởi tạo. Vui lòng cập nhật database và bổ sung chứng từ cho đơn cũ.");
        return new() {
            Id=order.Id,InvoiceId=invoice.Id,PurchaseContractId=contract.Id,
            InvoiceNumber=invoice.Number,ContractNumber=contract.Number,
            Status=useInvoice?invoice.OrderStatus:contract.Status,PaymentStatus=invoice.PaymentStatus,
            Total=useInvoice?invoice.Total:contract.Total,CreatedAt=useInvoice?invoice.CreatedAt:contract.CreatedAt,
            CompletedAt=contract.CompletedAt,PaymentDueAt=contract.PaymentDueAt,
            DeliveryDueAt=contract.DeliveryDueAt,WarrantyMonths=contract.WarrantyMonths,
            Customer=useInvoice?invoice.CustomerName:contract.CustomerName,
            Email=useInvoice?invoice.CustomerEmail:contract.CustomerEmail,
            Phone=useInvoice?invoice.CustomerPhone:contract.CustomerPhone,
            Address=useInvoice?invoice.CustomerAddress:contract.CustomerAddress,
            Note=useInvoice?invoice.Note:contract.Note,RowVersion=Convert.ToBase64String(order.RowVersion),
            Items=useInvoice?invoice.Items.OrderBy(x=>x.Id).Select(x=>new OrderDocumentItemDto(x.Code,x.Name,x.Year,x.Quantity,x.UnitPrice)).ToList()
                :contract.Items.OrderBy(x=>x.Id).Select(x=>new OrderDocumentItemDto(x.Code,x.Name,x.Year,x.Quantity,x.UnitPrice)).ToList(),
            Payments=await db.Payments.AsNoTracking().Where(x=>x.OrderId==order.Id).OrderBy(x=>x.At).ThenBy(x=>x.Id)
                .Select(x=>new OrderDocumentPaymentDto(x.Amount,x.Reference,x.At)).ToListAsync()
        };
    }
}
