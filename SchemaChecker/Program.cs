using Microsoft.Data.SqlClient;
using Dapper;

var connectionString = "Server=USAWSSTGWALDB20.awsnonprod.local,1433;Database=blink_copy;User Id=ai_ml;Password=Eyefinity@2025;TrustServerCertificate=True;Encrypt=True;";

Console.WriteLine("🔍 Finding Invoice-related Tables...\n");

using var connection = new SqlConnection(connectionString);

// Find all tables with "Invoice" in the name
var tablesQuery = @"
    SELECT TABLE_NAME
    FROM INFORMATION_SCHEMA.TABLES
    WHERE TABLE_NAME LIKE '%Invoice%'
        AND TABLE_TYPE = 'BASE TABLE'
    ORDER BY TABLE_NAME";

var tables = await connection.QueryAsync<string>(tablesQuery);

Console.WriteLine("📋 Invoice-related Tables:");
Console.WriteLine("==========================");
foreach (var table in tables)
{
    Console.WriteLine($"  {table}");
}

// Check if there's a LineItemId column in any of them
Console.WriteLine("\n🔍 Searching for LineItemId column...");
var lineItemQuery = @"
    SELECT TABLE_NAME, COLUMN_NAME
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE COLUMN_NAME = 'LineItemId'
        AND TABLE_NAME LIKE '%Invoice%'
    ORDER BY TABLE_NAME";

var lineItemTables = await connection.QueryAsync<dynamic>(lineItemQuery);

if (lineItemTables.Any())
{
    Console.WriteLine("✅ Tables with LineItemId:");
    foreach (var item in lineItemTables)
    {
        Console.WriteLine($"  {item.TABLE_NAME}.{item.COLUMN_NAME}");
    }
}
else
{
    Console.WriteLine("❌ No Invoice tables have LineItemId column");
}

// Check InvoiceDet columns
Console.WriteLine("\n📋 InvoiceDet Columns:");
Console.WriteLine("======================");
var invoiceDetQuery = @"
    SELECT COLUMN_NAME, DATA_TYPE
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_NAME = 'InvoiceDet'
    ORDER BY ORDINAL_POSITION";

var invoiceDetCols = await connection.QueryAsync<dynamic>(invoiceDetQuery);
foreach (var col in invoiceDetCols)
{
    Console.WriteLine($"  {col.COLUMN_NAME,-30} {col.DATA_TYPE}");
}

// Check BillingClaimLineItem columns
Console.WriteLine("\n📋 BillingClaimLineItem Columns:");
Console.WriteLine("=================================");
var lineItemQuery2 = @"
    SELECT COLUMN_NAME, DATA_TYPE
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_NAME = 'BillingClaimLineItem'
    ORDER BY ORDINAL_POSITION";

var lineItemCols = await connection.QueryAsync<dynamic>(lineItemQuery2);
foreach (var col in lineItemCols)
{
    Console.WriteLine($"  {col.COLUMN_NAME,-30} {col.DATA_TYPE}");
}

// Check BillingTransaction columns
Console.WriteLine("\n📋 BillingTransaction Columns:");
Console.WriteLine("==============================");
var transQuery = @"
    SELECT COLUMN_NAME, DATA_TYPE
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_NAME = 'BillingTransaction'
    ORDER BY ORDINAL_POSITION";

var transCols = await connection.QueryAsync<dynamic>(transQuery);
foreach (var col in transCols)
{
    Console.WriteLine($"  {col.COLUMN_NAME,-30} {col.DATA_TYPE}");
}

// Check BillingLineDetails columns
Console.WriteLine("\n📋 BillingLineDetails Columns:");
Console.WriteLine("===============================");
var lineDetailsQuery = @"
    SELECT COLUMN_NAME, DATA_TYPE
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_NAME = 'BillingLineDetails'
    ORDER BY ORDINAL_POSITION";

var lineDetailsCols = await connection.QueryAsync<dynamic>(lineDetailsQuery);
foreach (var col in lineDetailsCols)
{
    Console.WriteLine($"  {col.COLUMN_NAME,-30} {col.DATA_TYPE}");
}

Console.WriteLine("\n✅ Search complete!");
