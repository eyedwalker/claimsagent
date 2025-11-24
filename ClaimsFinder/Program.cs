using Microsoft.Data.SqlClient;
using Dapper;

var connectionString = "Server=USAWSSTGWALDB20.awsnonprod.local,1433;Database=blink_copy;User Id=ai_ml;Password=Eyefinity@2025;TrustServerCertificate=True;Encrypt=True;";

Console.WriteLine("🔍 Finding Claims with Multiple Revisions and Adjustments...\n");

using var connection = new SqlConnection(connectionString);

// Find claims with revisions and adjustments
var query = @"
    SELECT TOP 20
        bc.ClaimId,
        bc.ServiceDate,
        bcd.CarrierName,
        bcd.PlanName,
        li.LineItemId,
        COUNT(bld.ClaimDetailDataId) as VersionCount,
        COUNT(CASE WHEN bt.TransTypeId = 3 THEN 1 END) as Adjustments,
        COUNT(CASE WHEN bt.TransTypeId = 4 THEN 1 END) as WriteOffs,
        SUM(CASE WHEN bt.TransTypeId IN (3,4) THEN bt.Amount ELSE 0 END) as TotalAdjustmentAmount
    FROM BillingClaim bc WITH (NOLOCK)
    INNER JOIN BillingClaimData bcd WITH (NOLOCK) ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
    INNER JOIN BillingClaimLineItem li WITH (NOLOCK) ON li.ClaimId = bc.ClaimId
    INNER JOIN BillingLineDetails bld WITH (NOLOCK) ON bld.LineItemId = li.LineItemId
    LEFT JOIN BillingTransaction bt WITH (NOLOCK) ON bt.LineItemId = li.LineItemId AND bt.TransTypeId IN (3,4,5)
    WHERE bc.ServiceDate >= '2024-01-01'
    GROUP BY bc.ClaimId, bc.ServiceDate, bcd.CarrierName, bcd.PlanName, li.LineItemId
    HAVING COUNT(bld.ClaimDetailDataId) > 1  -- Has multiple versions
        OR COUNT(CASE WHEN bt.TransTypeId IN (3,4) THEN 1 END) > 0  -- Has adjustments/write-offs
    ORDER BY COUNT(bld.ClaimDetailDataId) DESC, COUNT(CASE WHEN bt.TransTypeId IN (3,4) THEN 1 END) DESC";

var results = await connection.QueryAsync<dynamic>(query);

Console.WriteLine("📋 Interesting Claims Found:");
Console.WriteLine("============================\n");

var claimGroups = results.GroupBy(r => r.ClaimId);

foreach (var group in claimGroups.Take(10))
{
    var first = group.First();
    Console.WriteLine($"🔹 Claim ID: {first.ClaimId}");
    Console.WriteLine($"   Service Date: {first.ServiceDate:MM/dd/yyyy}");
    Console.WriteLine($"   Carrier: {first.CarrierName}");
    Console.WriteLine($"   Plan: {first.PlanName}");
    Console.WriteLine($"   Line Items: {group.Count()}");
    
    var totalVersions = group.Sum(g => (int)g.VersionCount);
    var totalAdjustments = group.Sum(g => (int)g.Adjustments);
    var totalWriteoffs = group.Sum(g => (int)g.WriteOffs);
    var totalAmount = group.Sum(g => (decimal)g.TotalAdjustmentAmount);
    
    Console.WriteLine($"   📝 Total Versions: {totalVersions} (indicating {totalVersions - group.Count()} revisions)");
    Console.WriteLine($"   💰 Adjustments: {totalAdjustments}");
    Console.WriteLine($"   ✂️  Write-offs: {totalWriteoffs}");
    Console.WriteLine($"   💵 Total Adjustment Amount: ${totalAmount:N2}");
    Console.WriteLine();
}

// Find the most complex claim
var mostComplex = claimGroups
    .Select(g => new {
        ClaimId = g.Key,
        First = g.First(),
        Complexity = g.Sum(x => (int)x.VersionCount) + g.Sum(x => (int)x.Adjustments) + g.Sum(x => (int)x.WriteOffs)
    })
    .OrderByDescending(x => x.Complexity)
    .First();

Console.WriteLine("🏆 MOST COMPLEX CLAIM:");
Console.WriteLine("======================");
Console.WriteLine($"Claim ID: {mostComplex.ClaimId}");
Console.WriteLine($"Complexity Score: {mostComplex.Complexity}");
Console.WriteLine($"Carrier: {mostComplex.First.CarrierName}");
Console.WriteLine("\n✅ Use this claim ID to test the dashboard!");
Console.WriteLine($"\n🔗 Search for: {mostComplex.ClaimId}");
