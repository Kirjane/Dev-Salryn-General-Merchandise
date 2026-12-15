using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.VisualBasic.FileIO;
using Salryn.Api.Local.Services;
using Salryn.Composition.Local;
using Salryn.Core.Models;
using Salryn.Infrastructure.Paths;

var root = Path.Combine(
    Path.GetTempPath(),
    "salryn-reporting-qa-" + Guid.NewGuid().ToString("N")
);

var composition = SalrynLocalComposition.Create(
    DbPaths.CreateDevelopment(root)
);

void Check(bool condition, string name)
{
    if (!condition)
        throw new Exception("FAIL: " + name);

    Console.WriteLine("PASS: " + name);
}

var initialized =
    composition.DatabaseInitialization.InitializeDatabase();

Check(initialized.IsSuccess, "Full database initialization");

using (var connection = composition.ConnectionFactory.CreateConnection())
{
    connection.Open();

    void Exec(string sql, params (string Key, object Value)[] args)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;

        foreach (var arg in args)
            cmd.Parameters.AddWithValue(arg.Key, arg.Value);

        cmd.ExecuteNonQuery();
    }

    var cashier = Guid.NewGuid().ToString("D");

    Exec("""
        INSERT INTO users
            (id,username,display_name,password_hash,role_id,status,created_at)
        VALUES
            ($id,'qa-reporting','QA Cashier','synthetic',
            (SELECT id FROM roles LIMIT 1),1,$date);
        """,
        ("$id", cashier),
        ("$date", "2026-12-13T01:00:00Z"));

    void Sale(
        string receipt,
        long total,
        long paid,
        long change,
        long due,
        SaleStatus status,
        params (PaymentMethod Method, long Amount)[] payments)
    {
        var id = Guid.NewGuid().ToString("D");
        const string date = "2026-12-13T01:00:00Z";

        Exec("""
            INSERT INTO sales
                (id,receipt_no,sale_date,cashier_user_id,
                 subtotal_cents,total_cents,amount_paid_cents,
                 change_cents,status,created_at,balance_due_cents)
            VALUES
                ($id,$receipt,$date,$cashier,$total,$total,
                 $paid,$change,$status,$date,$due);
            """,
            ("$id", id),
            ("$receipt", receipt),
            ("$date", date),
            ("$cashier", cashier),
            ("$total", total),
            ("$paid", paid),
            ("$change", change),
            ("$status", (int)status),
            ("$due", due));

        foreach (var payment in payments)
            Exec("""
                INSERT INTO payments
                    (id,sale_id,method,amount_cents,paid_at)
                VALUES ($id,$sale,$method,$amount,$date);
                """,
                ("$id", Guid.NewGuid().ToString("D")),
                ("$sale", id),
                ("$method", (int)payment.Method),
                ("$amount", payment.Amount),
                ("$date", date));
    }

    Sale("QA-001",100000,105000,5000,0,SaleStatus.Completed,
        (PaymentMethod.Cash,45000),
        (PaymentMethod.GCash,30000),
        (PaymentMethod.GCash,30000));

    Sale("QA-002",35000,35000,0,0,SaleStatus.Completed,
        (PaymentMethod.GCash,35000));

    Sale("QA-003",50000,50000,0,0,SaleStatus.Completed,
        (PaymentMethod.Cash,50000));

    Sale("QA-004",20000,20000,0,0,SaleStatus.Voided,
        (PaymentMethod.GCash,20000));

    Sale("QA-005",30000,0,0,30000,SaleStatus.Completed);

    Sale("QA-006",10000,10000,0,0,SaleStatus.Completed,
        (PaymentMethod.Maya,10000));

    Sale("QA-007",5000,5000,0,0,SaleStatus.Completed,
        (PaymentMethod.Debit,5000));
}

var range = OwnerAnalyticsRange.Create(
    new DateOnly(2026,12,13),
    new DateOnly(2026,12,13)
).Value;

var service = new OwnerAnalyticsApiService(composition);
var exported = service.ExportSalesCsv(range);

Check(exported.IsSuccess, "CSV export execution");

using var parser = new TextFieldParser(
    new MemoryStream(exported.Value),
    Encoding.UTF8
);

parser.SetDelimiters(",");
parser.HasFieldsEnclosedInQuotes = true;

var headers = parser.ReadFields()!;
var rows = new List<string[]>();

while (!parser.EndOfData)
    rows.Add(parser.ReadFields()!);

long Sum(string column)
{
    int index = Array.IndexOf(headers, column);

    if (index < 0)
        throw new Exception("Missing CSV column: " + column);

    return rows.Sum(row => long.Parse(row[index]));
}

Check(rows.Count == 7, "Exactly seven historical receipts");

Check(Sum("Completed net cash cents") == 90000,
    "Net cash excludes change");

Check(Sum("Completed GCash cents") == 95000,
    "Actual GCash amount excludes voided payments");

Check(Sum("Completed Maya cents") == 10000,
    "Maya payment reconciliation");

Check(Sum("Completed debit cents") == 5000,
    "Debit payment reconciliation");

Check(Sum("Completed Utang originated cents") == 30000,
    "Utang reconciliation");

Check(Sum("Completed sale total cents") == 230000,
    "Completed sales reconciliation");

var mix = service.GetPaymentMix(range);

Check(mix.IsSuccess, "Payment Mix execution");

Check(mix.Value.Rows.Sum(x => x.AmountCents) == 230000,
    "Payment Mix total reconciliation");

var columns = new[]
{
    "Completed net cash cents",
    "Completed GCash cents",
    "Completed Maya cents",
    "Completed debit cents",
    "Completed Utang originated cents"
};

Check(columns.Sum(Sum) == Sum("Completed sale total cents"),
    "CSV payment totals equal completed sales");

Check(mix.Value.Rows.All(x =>
{
    string column = x.Method switch
    {
        "Cash received on sales (net of change)" => columns[0],
        "GCash payments" => columns[1],
        "Maya payments" => columns[2],
        "Debit card payments" => columns[3],
        "Utang originated" => columns[4],
        _ => throw new Exception("Unknown payment method")
    };

    return x.AmountCents == Sum(column);
}), "CSV and Payment Mix agree per payment method");

var repository =
    new Salryn.Infrastructure.Data.Repositories.Sales.SqliteSaleReadRepository(
        composition.ConnectionFactory);

var credit = await repository.SearchSalesAsync(
    new Salryn.Core.ReadModels.SaleHistoryFilter(
        null, null, null, SaleStatus.Completed, null,
        new Salryn.Core.ReadModels.PageRequest(1, 25),
        PaymentMethod.AccountsReceivable
    )
);

Check(credit.IsSuccess, "Utang filter executes");
Check(credit.Value.TotalCount == 1, "Credit-only receipt found");
Check(credit.Value.Items.Single().ReceiptNo == "QA-005",
    "Correct credit transaction");
Check(credit.Value.Items.Single().CreditOriginated.Cents == 30000,
    "Original credit amount equals PHP 300");
Check(credit.Value.Items.Single().Payments.Count == 0,
    "No fabricated payment records");

foreach (var (method, expectedRows, expectedAmount) in new[]
{
    ("Cash", 2, 90000L),
    ("GCash", 2, 95000L),
    ("Maya", 1, 10000L),
    ("Debit", 1, 5000L),
    ("AccountsReceivable", 1, 30000L)
})
{
    var filtered = service.ExportSalesCsv(range, method);

    Check(filtered.IsSuccess, method + " CSV execution");

    using var filteredParser = new TextFieldParser(
        new MemoryStream(filtered.Value), Encoding.UTF8);

    filteredParser.SetDelimiters(",");
    filteredParser.HasFieldsEnclosedInQuotes = true;

    var filteredHeaders = filteredParser.ReadFields()!;
    var filteredRows = new List<string[]>();

    while (!filteredParser.EndOfData)
        filteredRows.Add(filteredParser.ReadFields()!);

    int amountIndex = Array.IndexOf(
        filteredHeaders, "Selected payment amount cents");

    Check(filteredRows.Count == expectedRows,
        method + " filtered receipt count");

    Check(filteredRows.Sum(row => long.Parse(row[amountIndex]))
        == expectedAmount, method + " selected amount reconciliation");

    Check(filteredRows.All(row => row[0] != "QA-004"),
        method + " excludes voided transactions");
}

Check(service.ExportSalesCsv(range, "Unsupported").IsFailure,
    "Unsupported payment filter rejected");

Console.WriteLine("ALL 39 REPORTING CHECKS PASSED");
Console.WriteLine("Disposable database: " + root);
