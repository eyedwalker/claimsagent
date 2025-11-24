using Microsoft.Data.SqlClient;
using Dapper;

var connectionString = "Server=USAWSSTGWALDB20.awsnonprod.local,1433;Database=blink_copy;User Id=ai_ml;Password=Eyefinity@2025;TrustServerCertificate=True;Encrypt=True;";

Console.WriteLine("🔍 Finding Claims with Adjustments...\n");

using var connection = new SqlConnection(connectionString);

// First, find tables with "adjustment" in the name
Console.WriteLine("📋 Tables with 'Adjustment' in name:");
Console.WriteLine("=====================================");
var adjTables = await connection.QueryAsync<string>(@"
    SELECT TABLE_NAME
    FROM INFORMATION_SCHEMA.TABLES
    WHERE TABLE_NAME LIKE '%Adjust%'
    ORDER BY TABLE_NAME");

foreach (var table in adjTables)
{
    Console.WriteLine($"  {table}");
}

// Sample a few transactions to see TransTypeId patterns
Console.WriteLine("\n📊 Sample BillingTransactions:");
Console.WriteLine("===============================");
var sampleTrans = await connection.QueryAsync<dynamic>(@"
    SELECT TOP 20
        TransId, LineItemId, TransTypeId, Amount, TransactionDate
    FROM BillingTransaction WITH (NOLOCK)
    WHERE TransTypeId > 2 AND ABS(Amount) > 0
    ORDER BY TransactionDate DESC");

foreach (var st in sampleTrans)
{
    Console.WriteLine($"  Trans: {st.TransId} | Line: {st.LineItemId} | Type: {st.TransTypeId} | Amount: ${st.Amount:N2} | Date: {st.TransactionDate:MM/dd/yyyy}");
}

// Find claims with adjustments (Type 3+)
Console.WriteLine("\n🎯 Claims with Adjustments (TransTypeId > 2):");
Console.WriteLine("==============================================");
var claimsWithAdj = await connection.QueryAsync<dynamic>(@"
    SELECT TOP 10
        bc.ClaimId,
        bc.ServiceDate,
        bcd.CarrierName,
        li.LineItemId,
        bt.TransTypeId,
        bt.Amount,
        bt.TransactionDate,
        bt.AdjustmentReasonID,
        bt.WriteoffReasonID
    FROM BillingClaim bc WITH (NOLOCK)
    INNER JOIN BillingClaimData bcd WITH (NOLOCK) ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
    INNER JOIN BillingClaimLineItem li WITH (NOLOCK) ON li.ClaimId = bc.ClaimId
    INNER JOIN BillingTransaction bt WITH (NOLOCK) ON bt.LineItemId = li.LineItemId
    WHERE bt.TransTypeId IN (3,4,5,6,7,8)
        AND bc.ServiceDate >= '2024-01-01'
        AND bt.Amount <> 0
    ORDER BY ABS(bt.Amount) DESC");

foreach (var claim in claimsWithAdj)
{
    Console.WriteLine($"\n  Claim ID: {claim.ClaimId}");
    Console.WriteLine($"    Line Item: {claim.LineItemId}");
    Console.WriteLine($"    Carrier: {claim.CarrierName}");
    Console.WriteLine($"    Trans Type: {claim.TransTypeId}");
    Console.WriteLine($"    Amount: ${claim.Amount:N2}");
    Console.WriteLine($"    Date: {claim.TransactionDate:MM/dd/yyyy}");
    Console.WriteLine($"    Adj Reason ID: {claim.AdjustmentReasonID}");
    Console.WriteLine($"    Write-off Reason ID: {claim.WriteoffReasonID}");
}

// Get a summary for one claim
if (claimsWithAdj.Any())
{
    var testClaim = claimsWithAdj.First();
    Console.WriteLine($"\n🎯 DETAILED ANALYSIS - Claim {testClaim.ClaimId}:");
    Console.WriteLine("================================================");
    
    var details = await connection.QueryAsync<dynamic>($@"
        SELECT 
            bt.TransId,
            bt.TransTypeId,
            bt.Amount,
            bt.TransactionDate,
            bt.AdjustmentReasonID,
            bt.WriteoffReasonID,
            bt.InsAR,
            bt.PatAR
        FROM BillingTransaction bt WITH (NOLOCK)
        WHERE bt.LineItemId = {testClaim.LineItemId}
        ORDER BY bt.TransactionDate");
    
    foreach (var trans in details)
    {
        var typeName = trans.TransTypeId switch {
            1 => "Insurance Payment",
            2 => "Patient Payment",
            3 => "Adjustment",
            4 => "Write-off",
            5 => "Refund",
            _ => $"Type {trans.TransTypeId}"
        };
        
        Console.WriteLine($"  {trans.TransactionDate:MM/dd/yyyy} | {typeName,-20} | ${trans.Amount,10:N2} | InsAR: ${trans.InsAR:N2} | PatAR: ${trans.PatAR:N2}");
    }
    
    Console.WriteLine($"\n✅ USE THIS CLAIM TO TEST: {testClaim.ClaimId}");
}

Console.WriteLine("\n✅ Search complete!");
