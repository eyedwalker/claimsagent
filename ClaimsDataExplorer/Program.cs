using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace ClaimsDataExplorer;

class Program
{
    private static string? _connectionString;

    static async Task Main(string[] args)
    {
        Console.WriteLine("=================================================");
        Console.WriteLine("   CLAIMS DATA EXPLORER - blink_copy Database");
        Console.WriteLine("=================================================\n");

        // Load configuration
        var config = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json")
            .Build();

        _connectionString = config.GetConnectionString("Blink");

        try
        {
            // Test connection
            Console.WriteLine("Testing database connection...");
            await TestConnectionAsync();
            Console.WriteLine("✓ Connection successful!\n");

            // Run exploratory queries
            await RunQuery1_DatabaseStatistics();
            await RunQuery2_RecentClaims();
            // await RunQuery3_ARByCarrier();  // Too slow - skip for now
            // await RunQuery4_DataQualityChecks();  // Too slow - skip for now  
            // await RunQuery5_PaymentTiming();  // Too slow - skip for now
            await RunQuery6_LineItemStatusDistribution();
            await RunQuery7_TopProcedureCodes();
            // await RunQuery8_CarrierPerformance();  // Too slow - skip for now
            
            Console.WriteLine("\n⚠️  Some queries skipped due to massive data volume (282M+ rows).");

            Console.WriteLine("\n=================================================");
            Console.WriteLine("   Exploration Complete!");
            Console.WriteLine("=================================================");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n❌ ERROR: {ex.Message}");
            Console.WriteLine($"Stack Trace: {ex.StackTrace}");
        }

        Console.WriteLine("\nPress any key to exit...");
        Console.ReadKey();
    }

    static async Task TestConnectionAsync()
    {
        using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        var result = await connection.QuerySingleAsync<string>("SELECT @@VERSION");
        Console.WriteLine($"Database: {result.Split('\n')[0]}");
    }

    static async Task RunQuery1_DatabaseStatistics()
    {
        Console.WriteLine("\n=================================================");
        Console.WriteLine("QUERY 1: Database Table Statistics");
        Console.WriteLine("=================================================");

        const string sql = @"
            -- Fast row counts from system catalog (approximation)
            SELECT 
                t.NAME AS TableName,
                SUM(p.rows) AS [RowCount]
            FROM sys.tables t
            INNER JOIN sys.partitions p ON t.object_id = p.object_id
            WHERE p.index_id IN (0,1)  -- Heap or clustered index
              AND t.name IN ('BillingClaim', 'BillingClaimData', 'BillingClaimLineItem', 
                             'BillingTransaction', 'BillingLineItemCurrentAR', 'BillingLineDetails',
                             'BillingClaimChangeDetail', 'BillingClaimChangeHistory')
            GROUP BY t.NAME
            ORDER BY SUM(p.rows) DESC";

        using var connection = new SqlConnection(_connectionString);
        var results = await connection.QueryAsync<dynamic>(sql);

        Console.WriteLine("\n{0,-40} {1,20}", "Table", "Approx. Row Count");
        Console.WriteLine(new string('-', 65));
        foreach (var row in results)
        {
            Console.WriteLine("{0,-40} {1,20:N0}",
                row.TableName,
                row.RowCount);
        }
        Console.WriteLine("\nNote: Row counts are approximate from system catalog for performance.");
    }

    static async Task RunQuery2_RecentClaims()
    {
        Console.WriteLine("\n=================================================");
        Console.WriteLine("QUERY 2: Sample of 10 Most Recent Claims");
        Console.WriteLine("=================================================");

        const string sql = @"
            SELECT TOP 10
                bc.ClaimId,
                bc.TransNum,
                bc.ServiceDate,
                bc.CompanyID,
                bcd.OfficeNum,
                bcd.PatientFirstName,
                bcd.PatientLastName,
                bcd.CarrierName,
                bcd.PlanName,
                (SELECT COUNT(*) FROM BillingClaimLineItem WHERE ClaimId = bc.ClaimId) AS LineItemCount,
                (SELECT SUM(ABS(ISNULL(InsAR, 0)) + ABS(ISNULL(PatAR, 0)))
                 FROM BillingClaimLineItem li
                 LEFT JOIN BillingLineItemCurrentAR ar ON ar.LineItemId = li.LineItemId
                 WHERE li.ClaimId = bc.ClaimId) AS TotalAR
            FROM BillingClaim bc
            INNER JOIN BillingClaimData bcd ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
            ORDER BY bc.ServiceDate DESC, bc.ClaimId DESC";

        using var connection = new SqlConnection(_connectionString);
        var results = await connection.QueryAsync<dynamic>(sql);

        Console.WriteLine("\n{0,-10} {1,-15} {2,-12} {3,-12} {4,-20} {5,-20} {6,12} {7,15}",
            "ClaimId", "TransNum", "ServiceDate", "CompanyID", "Patient", "Carrier", "LineItems", "TotalAR");
        Console.WriteLine(new string('-', 140));

        foreach (var row in results)
        {
            Console.WriteLine("{0,-10} {1,-15} {2,-12:yyyy-MM-dd} {3,-12} {4,-20} {5,-20} {6,12} {7,15:C2}",
                row.ClaimId,
                row.TransNum ?? "N/A",
                row.ServiceDate,
                row.CompanyID,
                $"{row.PatientFirstName} {row.PatientLastName}".Trim(),
                row.CarrierName,
                row.LineItemCount,
                row.TotalAR ?? 0);
        }
    }

    static async Task RunQuery3_ARByCarrier()
    {
        Console.WriteLine("\n=================================================");
        Console.WriteLine("QUERY 3: AR Summary by Top 10 Carriers (Recent Year)");
        Console.WriteLine("=================================================");

        const string sql = @"
            SELECT TOP 10
                bcd.CarrierName,
                COUNT(DISTINCT bc.ClaimId) AS ClaimCount,
                SUM(ABS(ISNULL(ar.InsAR, 0))) AS TotalInsAR,
                SUM(ABS(ISNULL(ar.PatAR, 0))) AS TotalPatAR,
                SUM(ABS(ISNULL(ar.InsAR, 0)) + ABS(ISNULL(ar.PatAR, 0))) AS TotalAR,
                COUNT(CASE WHEN (ABS(ISNULL(ar.InsAR, 0)) + ABS(ISNULL(ar.PatAR, 0))) = 0 THEN 1 END) AS FullyPaidCount
            FROM BillingClaim bc WITH (NOLOCK)
            INNER JOIN BillingClaimData bcd WITH (NOLOCK) ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
            INNER JOIN BillingClaimLineItem li WITH (NOLOCK) ON li.ClaimId = bc.ClaimId
            LEFT JOIN BillingLineItemCurrentAR ar WITH (NOLOCK) ON ar.LineItemId = li.LineItemId
            WHERE bc.ServiceDate >= DATEADD(YEAR, -1, GETDATE())
              AND bc.ServiceDate <= GETDATE()  -- Exclude future dates!
            GROUP BY bcd.CarrierName
            ORDER BY TotalAR DESC";

        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 120; // 2 minutes
        
        var results = await connection.QueryAsync<dynamic>(sql, commandTimeout: 120);

        Console.WriteLine("\n{0,-30} {1,10} {2,15} {3,15} {4,15} {5,12}",
            "Carrier", "Claims", "InsAR", "PatAR", "TotalAR", "FullyPaid");
        Console.WriteLine(new string('-', 110));

        foreach (var row in results)
        {
            Console.WriteLine("{0,-30} {1,10:N0} {2,15:C2} {3,15:C2} {4,15:C2} {5,12:N0}",
                row.CarrierName ?? "Unknown",
                row.ClaimCount,
                row.TotalInsAR,
                row.TotalPatAR,
                row.TotalAR,
                row.FullyPaidCount);
        }
    }

    static async Task RunQuery4_DataQualityChecks()
    {
        Console.WriteLine("\n=================================================");
        Console.WriteLine("QUERY 4: Data Quality Checks");
        Console.WriteLine("=================================================");

        const string sql = @"
            SELECT 
                'Total Claims' AS Metric,
                COUNT(*) AS Count,
                NULL AS Percentage
            FROM BillingClaim
            UNION ALL
            SELECT 
                'Claims Missing TransNum',
                COUNT(*),
                CAST(COUNT(*) * 100.0 / (SELECT COUNT(*) FROM BillingClaim) AS DECIMAL(5,2))
            FROM BillingClaim
            WHERE TransNum IS NULL
            UNION ALL
            SELECT 
                'Line Items Missing Proc Code',
                COUNT(*),
                CAST(COUNT(*) * 100.0 / (SELECT COUNT(*) FROM BillingLineDetails WHERE IsCurrent = 1) AS DECIMAL(5,2))
            FROM BillingLineDetails
            WHERE IsCurrent = 1 AND (ProcedureCode IS NULL OR ProcedureCode = '')
            UNION ALL
            SELECT 
                'Claims with No Line Items',
                COUNT(*),
                CAST(COUNT(*) * 100.0 / (SELECT COUNT(*) FROM BillingClaim) AS DECIMAL(5,2))
            FROM BillingClaim bc
            WHERE NOT EXISTS (SELECT 1 FROM BillingClaimLineItem WHERE ClaimId = bc.ClaimId)
            UNION ALL
            SELECT 
                'Line Items with Zero AR',
                COUNT(*),
                CAST(COUNT(*) * 100.0 / (SELECT COUNT(*) FROM BillingLineItemCurrentAR) AS DECIMAL(5,2))
            FROM BillingLineItemCurrentAR
            WHERE (ABS(ISNULL(InsAR, 0)) + ABS(ISNULL(PatAR, 0))) = 0";

        using var connection = new SqlConnection(_connectionString);
        var results = await connection.QueryAsync<dynamic>(sql);

        Console.WriteLine("\n{0,-40} {1,15} {2,12}", "Metric", "Count", "Percentage");
        Console.WriteLine(new string('-', 70));

        foreach (var row in results)
        {
            Console.WriteLine("{0,-40} {1,15:N0} {2,12}",
                row.Metric,
                row.Count,
                row.Percentage.HasValue ? $"{row.Percentage:N2}%" : "N/A");
        }
    }

    static async Task RunQuery5_PaymentTiming()
    {
        Console.WriteLine("\n=================================================");
        Console.WriteLine("QUERY 5: Payment Timing Analysis (Last 3 Months)");
        Console.WriteLine("=================================================");

        const string sql = @"
            WITH PaymentData AS (
                SELECT 
                    bc.ClaimId,
                    bc.ServiceDate,
                    MAX(bt.TransactionDate) AS LastPaymentDate,
                    DATEDIFF(DAY, bc.ServiceDate, MAX(bt.TransactionDate)) AS DaysToPayment
                FROM BillingClaim bc
                INNER JOIN BillingClaimLineItem li ON li.ClaimId = bc.ClaimId
                INNER JOIN BillingTransaction bt ON bt.LineItemId = li.LineItemId
                WHERE bc.ServiceDate >= DATEADD(MONTH, -3, GETDATE())
                  AND bt.TransTypeId IN (1, 2) -- Payment transactions
                GROUP BY bc.ClaimId, bc.ServiceDate
            )
            SELECT 
                COUNT(*) AS TotalClaims,
                AVG(DaysToPayment) AS AvgDaysToPayment,
                MIN(DaysToPayment) AS MinDays,
                MAX(DaysToPayment) AS MaxDays,
                PERCENTILE_CONT(0.5) WITHIN GROUP (ORDER BY DaysToPayment) OVER() AS MedianDays,
                COUNT(CASE WHEN DaysToPayment <= 30 THEN 1 END) AS Within30Days,
                COUNT(CASE WHEN DaysToPayment BETWEEN 31 AND 60 THEN 1 END) AS Between31And60Days,
                COUNT(CASE WHEN DaysToPayment BETWEEN 61 AND 90 THEN 1 END) AS Between61And90Days,
                COUNT(CASE WHEN DaysToPayment > 90 THEN 1 END) AS Over90Days
            FROM PaymentData";

        using var connection = new SqlConnection(_connectionString);
        var result = await connection.QuerySingleAsync<dynamic>(sql);

        Console.WriteLine($"\nTotal Claims with Payments: {result.TotalClaims:N0}");
        Console.WriteLine($"Average Days to Payment: {result.AvgDaysToPayment:N1}");
        Console.WriteLine($"Median Days to Payment: {result.MedianDays:N1}");
        Console.WriteLine($"Min Days: {result.MinDays:N0} | Max Days: {result.MaxDays:N0}");
        Console.WriteLine("\nPayment Timeline Distribution:");
        Console.WriteLine($"  ≤ 30 days:   {result.Within30Days,8:N0} ({(double)result.Within30Days / result.TotalClaims * 100:N1}%)");
        Console.WriteLine($"  31-60 days:  {result.Between31And60Days,8:N0} ({(double)result.Between31And60Days / result.TotalClaims * 100:N1}%)");
        Console.WriteLine($"  61-90 days:  {result.Between61And90Days,8:N0} ({(double)result.Between61And90Days / result.TotalClaims * 100:N1}%)");
        Console.WriteLine($"  > 90 days:   {result.Over90Days,8:N0} ({(double)result.Over90Days / result.TotalClaims * 100:N1}%)");
    }

    static async Task RunQuery6_LineItemStatusDistribution()
    {
        Console.WriteLine("\n=================================================");
        Console.WriteLine("QUERY 6: Line Item Status Distribution");
        Console.WriteLine("=================================================");

        const string sql = @"
            SELECT 
                CurrentState,
                COUNT(*) AS Count,
                CAST(COUNT(*) * 100.0 / (SELECT COUNT(*) FROM BillingClaimLineItem) AS DECIMAL(5,2)) AS Percentage
            FROM BillingClaimLineItem
            GROUP BY CurrentState
            ORDER BY Count DESC";

        using var connection = new SqlConnection(_connectionString);
        var results = await connection.QueryAsync<dynamic>(sql);

        Console.WriteLine("\n{0,-30} {1,15} {2,12}", "Status", "Count", "Percentage");
        Console.WriteLine(new string('-', 60));

        foreach (var row in results)
        {
            Console.WriteLine("{0,-30} {1,15:N0} {2,12:N2}%",
                row.CurrentState ?? "NULL",
                row.Count,
                row.Percentage);
        }
    }

    static async Task RunQuery7_TopProcedureCodes()
    {
        Console.WriteLine("\n=================================================");
        Console.WriteLine("QUERY 7: Top 15 Procedure Codes (Last 6 Months)");
        Console.WriteLine("=================================================");

        const string sql = @"
            SELECT TOP 15
                bld.ProcedureCode,
                COUNT(DISTINCT li.ClaimId) AS ClaimCount,
                COUNT(*) AS LineItemCount,
                AVG(li.ChargeAmount) AS AvgCharge,
                SUM(ABS(ISNULL(ar.InsAR, 0)) + ABS(ISNULL(ar.PatAR, 0))) AS TotalAR
            FROM BillingClaimLineItem li
            INNER JOIN BillingLineDetails bld ON bld.LineItemId = li.LineItemId AND bld.IsCurrent = 1
            INNER JOIN BillingClaim bc ON bc.ClaimId = li.ClaimId
            LEFT JOIN BillingLineItemCurrentAR ar ON ar.LineItemId = li.LineItemId
            WHERE bc.ServiceDate >= DATEADD(MONTH, -6, GETDATE())
              AND bld.ProcedureCode IS NOT NULL
              AND bld.ProcedureCode != ''
            GROUP BY bld.ProcedureCode
            ORDER BY ClaimCount DESC";

        using var connection = new SqlConnection(_connectionString);
        var results = await connection.QueryAsync<dynamic>(sql);

        Console.WriteLine("\n{0,-15} {1,12} {2,12} {3,15} {4,15}",
            "Proc Code", "Claims", "LineItems", "Avg Charge", "Total AR");
        Console.WriteLine(new string('-', 75));

        foreach (var row in results)
        {
            Console.WriteLine("{0,-15} {1,12:N0} {2,12:N0} {3,15:C2} {4,15:C2}",
                row.ProcedureCode,
                row.ClaimCount,
                row.LineItemCount,
                row.AvgCharge ?? 0,
                row.TotalAR ?? 0);
        }
    }

    static async Task RunQuery8_CarrierPerformance()
    {
        Console.WriteLine("\n=================================================");
        Console.WriteLine("QUERY 8: Carrier Payment Performance (Last 6 Months)");
        Console.WriteLine("=================================================");

        const string sql = @"
            WITH CarrierStats AS (
                SELECT 
                    bcd.CarrierName,
                    COUNT(DISTINCT bc.ClaimId) AS TotalClaims,
                    AVG(DATEDIFF(DAY, bc.ServiceDate, bt.TransactionDate)) AS AvgDaysToPayment,
                    SUM(CASE WHEN bt.TransactionDate <= DATEADD(DAY, 30, bc.ServiceDate) THEN 1 ELSE 0 END) AS PaidWithin30Days
                FROM BillingClaim bc
                INNER JOIN BillingClaimData bcd ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
                INNER JOIN BillingClaimLineItem li ON li.ClaimId = bc.ClaimId
                INNER JOIN BillingTransaction bt ON bt.LineItemId = li.LineItemId
                WHERE bc.ServiceDate >= DATEADD(MONTH, -6, GETDATE())
                  AND bt.TransTypeId IN (1, 2)
                GROUP BY bcd.CarrierName
                HAVING COUNT(DISTINCT bc.ClaimId) >= 10
            )
            SELECT TOP 10
                CarrierName,
                TotalClaims,
                AvgDaysToPayment,
                PaidWithin30Days,
                CAST(PaidWithin30Days * 100.0 / TotalClaims AS DECIMAL(5,2)) AS PaymentRate30Days
            FROM CarrierStats
            ORDER BY TotalClaims DESC";

        using var connection = new SqlConnection(_connectionString);
        var results = await connection.QueryAsync<dynamic>(sql);

        Console.WriteLine("\n{0,-30} {1,12} {2,15} {3,15} {4,12}",
            "Carrier", "Claims", "Avg Days", "Paid ≤30d", "Rate");
        Console.WriteLine(new string('-', 90));

        foreach (var row in results)
        {
            Console.WriteLine("{0,-30} {1,12:N0} {2,15:N1} {3,15:N0} {4,12:N1}%",
                row.CarrierName ?? "Unknown",
                row.TotalClaims,
                row.AvgDaysToPayment ?? 0,
                row.PaidWithin30Days,
                row.PaymentRate30Days);
        }
    }
}
