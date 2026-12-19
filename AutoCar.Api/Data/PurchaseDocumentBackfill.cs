namespace AutoCar.Api.Data;

// SQL for the SeparateOrderDocuments migration. Retain this version for old database upgrades.
public static class PurchaseDocumentBackfill
{
    public static string Sql(bool postgres)
    {
        string Q(string name)=>postgres?$"\"{name}\"":$"[{name}]";
        string T(string name)=>(postgres?"autocar.":"dbo.")+Q(name);
        string C(string alias,string name)=>alias+"."+Q(name);
        string Cols(params string[] names)=>string.Join(",",names.Select(Q));
        var id=C("o","Id");
        var digits=postgres?$"lpad({id}::text,greatest(6,length({id}::text)),'0')"
            :$"CASE WHEN {id}<1000000 THEN RIGHT('000000'+CONVERT(varchar(11),{id}),6) ELSE CONVERT(varchar(11),{id}) END";
        var orderFrom=$"FROM {T("Orders")} o JOIN {T("AspNetUsers")} u ON {C("u","Id")}={C("o","UserId")}";
        var customer=$"{C("u","FullName")},{C("u","Email")},{C("u","PhoneNumber")},{C("u","Address")}";
        var warranty=postgres?$"{C("o","CompletedAt")} + make_interval(months => {C("o","WarrantyMonths")})"
            :$"DATEADD(month,{C("o","WarrantyMonths")},{C("o","CompletedAt")})";
        var sql=$"""
            INSERT INTO {T("Invoices")} ({Cols("Id","OrderId","Number","CreatedAt","CustomerName","CustomerEmail","CustomerPhone","CustomerAddress","Total","PaidAmount","OrderStatus","PaymentStatus","Note")})
            SELECT {id},{id},'HD-' || {digits},{C("o","CreatedAt")},{customer},{C("o","Total")},
                COALESCE((SELECT SUM({C("p","Amount")}) FROM {T("Payments")} p WHERE {C("p","OrderId")}={id}),0),
                {C("o","Status")},{C("o","PaymentStatus")},{C("o","Note")}
            {orderFrom} WHERE NOT EXISTS (SELECT 1 FROM {T("Invoices")} d WHERE {C("d","OrderId")}={id});

            INSERT INTO {T("PurchaseContracts")} ({Cols("Id","OrderId","Number","CreatedAt","CustomerName","CustomerEmail","CustomerPhone","CustomerAddress","Total","Status","PaymentDueAt","DeliveryDueAt","WarrantyMonths","CompletedAt","WarrantyEndsAt","Note")})
            SELECT {id},{id},'HDMX-' || {digits},{C("o","CreatedAt")},{customer},{C("o","Total")},{C("o","Status")},
                {C("o","PaymentDueAt")},{C("o","DeliveryDueAt")},{C("o","WarrantyMonths")},{C("o","CompletedAt")},
                CASE WHEN {C("o","CompletedAt")} IS NOT NULL AND {C("o","WarrantyMonths")} IS NOT NULL THEN {warranty} ELSE NULL END,{C("o","Note")}
            {orderFrom} WHERE NOT EXISTS (SELECT 1 FROM {T("PurchaseContracts")} d WHERE {C("d","OrderId")}={id});
            """;
        foreach(var (table,fk) in new[]{("InvoiceItems","InvoiceId"),("PurchaseContractItems","PurchaseContractId")})
            sql+=$"""

                INSERT INTO {T(table)} ({Cols("Id",fk,"Code","Name","Year","Quantity","UnitPrice")})
                SELECT {C("i","Id")},{C("i","OrderId")},{C("v","Code")},
                    {C("b","Name")} || ' ' || {C("m","Name")} || ' ' || {C("v","Name")},
                    {C("v","Year")},{C("i","Quantity")},{C("i","UnitPrice")}
                FROM {T("OrderItems")} i JOIN {T("CarVariants")} v ON {C("v","Id")}={C("i","CarVariantId")}
                JOIN {T("CarModels")} m ON {C("m","Id")}={C("v","CarModelId")}
                JOIN {T("Brands")} b ON {C("b","Id")}={C("m","BrandId")}
                WHERE NOT EXISTS (SELECT 1 FROM {T(table)} d WHERE {C("d","Id")}={C("i","Id")});
                """;
        return postgres?sql:sql.Replace(" || "," + ");
    }

    public const string PostgresSecurity = """
        ALTER TABLE autocar."Invoices" ENABLE ROW LEVEL SECURITY;
        ALTER TABLE autocar."InvoiceItems" ENABLE ROW LEVEL SECURITY;
        ALTER TABLE autocar."PurchaseContracts" ENABLE ROW LEVEL SECURITY;
        ALTER TABLE autocar."PurchaseContractItems" ENABLE ROW LEVEL SECURITY;
        REVOKE ALL ON autocar."Invoices",autocar."InvoiceItems",autocar."PurchaseContracts",autocar."PurchaseContractItems" FROM PUBLIC;
        DO $security$
        DECLARE role_name text;
        BEGIN
            FOREACH role_name IN ARRAY ARRAY['anon','authenticated'] LOOP
                IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname=role_name) THEN
                    EXECUTE format('REVOKE ALL ON autocar."Invoices",autocar."InvoiceItems",autocar."PurchaseContracts",autocar."PurchaseContractItems" FROM %I',role_name);
                END IF;
            END LOOP;
        END;
        $security$;
        """;
}
