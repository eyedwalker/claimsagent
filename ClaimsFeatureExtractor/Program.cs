using System.Data;
using System.Globalization;
using CsvHelper;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace ClaimsFeatureExtractor;

class Program
{
    private static string? _connectionString;
    private static IConfiguration? _config;

    static async Task Main(string[] args)
    {
        Console.WriteLine("===========================================================");
        Console.WriteLine("   CLAIMS PAYMENT PREDICTION - FEATURE EXTRACTOR");
        Console.WriteLine("   Phase 1: Extract Training Data from Fully Paid Claims");
        Console.WriteLine("===========================================================\n");

        // Load configuration
        _config = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json")
            .Build();

        _connectionString = _config.GetConnectionString("Blink");

        var outputDir = _config["FeatureExtraction:OutputDirectory"] ?? "./output";
        Directory.CreateDirectory(outputDir);

        try
        {
            Console.WriteLine("Testing database connection...");
            await TestConnectionAsync();
            Console.WriteLine("✓ Connected to blink_copy\n");

            // Phase 1: Extract fully paid claims
            Console.WriteLine("=== STEP 1: Identify Fully Paid Claims (Last 18 Months) ===\n");
            var fullyPaidClaims = await ExtractFullyPaidClaimsAsync();
            Console.WriteLine($"✓ Found {fullyPaidClaims.Count:N0} fully paid claims");

            // Save to CSV
            var claimsFile = Path.Combine(outputDir, "fully_paid_claims.csv");
            await SaveToCsvAsync(fullyPaidClaims, claimsFile);
            Console.WriteLine($"✓ Saved to {claimsFile}\n");

            // Phase 2: Extract line item features
            Console.WriteLine("=== STEP 2: Extract Line Item Payment Features ===\n");
            var lineItemFeatures = await ExtractLineItemFeaturesAsync(fullyPaidClaims.Select(c => c.ClaimId).ToList());
            Console.WriteLine($"✓ Extracted {lineItemFeatures.Count:N0} line items");

            var lineItemsFile = Path.Combine(outputDir, "line_item_features.csv");
            await SaveToCsvAsync(lineItemFeatures, lineItemsFile);
            Console.WriteLine($"✓ Saved to {lineItemsFile}\n");

            // Phase 3: Carrier/Plan statistics
            Console.WriteLine("=== STEP 3: Calculate Carrier/Plan Payment Statistics ===\n");
            var carrierStats = await CalculateCarrierStatsAsync(lineItemFeatures);
            Console.WriteLine($"✓ Calculated stats for {carrierStats.Count:N0} carrier/plan/procedure combinations");

            var statsFile = Path.Combine(outputDir, "carrier_plan_stats.csv");
            await SaveToCsvAsync(carrierStats, statsFile);
            Console.WriteLine($"✓ Saved to {statsFile}\n");

            // Summary report
            Console.WriteLine("===========================================================");
            Console.WriteLine("   EXTRACTION COMPLETE!");
            Console.WriteLine("===========================================================");
            Console.WriteLine($"\nOutput Directory: {Path.GetFullPath(outputDir)}");
            Console.WriteLine($"\nFiles Created:");
            Console.WriteLine($"  1. fully_paid_claims.csv      - {fullyPaidClaims.Count:N0} claims");
            Console.WriteLine($"  2. line_item_features.csv     - {lineItemFeatures.Count:N0} line items");
            Console.WriteLine($"  3. carrier_plan_stats.csv     - {carrierStats.Count:N0} statistics");
            
            PrintTopCarriers(fullyPaidClaims);
            PrintDataQualityMetrics(lineItemFeatures);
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

    static async Task<List<FullyPaidClaim>> ExtractFullyPaidClaimsAsync()
    {
        var monthsBack = int.Parse(_config!["FeatureExtraction:MonthsBack"] ?? "6");
        var minDate = DateTime.Parse(_config!["FeatureExtraction:MinServiceDate"] ?? "2024-01-01");
        var maxLimit = int.Parse(_config!["FeatureExtraction:MaxClaimsLimit"] ?? "100000");
        var timeout = int.Parse(_config!["FeatureExtraction:CommandTimeoutSeconds"] ?? "600");

        var sql = $@"
            SELECT TOP {maxLimit}
                bc.ClaimId,
                bc.ServiceDate,
                bc.CompanyID AS CompanyId,
                bcd.CarrierId,
                bcd.CarrierName,
                bcd.PlanId,
                bcd.PlanName,
                bcd.OfficeNum,
                DATEDIFF(YEAR, bcd.PatientDob, bc.ServiceDate) AS PatientAge,
                bcd.PatientSex,
                COUNT(DISTINCT li.LineItemId) AS TotalLineItems,
                0 AS TotalCharges,
                SUM(ABS(ISNULL(ar.InsAR, 0))) AS TotalInsAR,
                SUM(ABS(ISNULL(ar.PatAR, 0))) AS TotalPatAR
            FROM BillingClaim bc WITH (NOLOCK)
            INNER JOIN BillingClaimData bcd WITH (NOLOCK) ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
            INNER JOIN BillingClaimLineItem li WITH (NOLOCK) ON li.ClaimId = bc.ClaimId
            LEFT JOIN BillingLineItemCurrentAR ar WITH (NOLOCK) ON ar.LineItemId = li.LineItemId
            WHERE bc.ServiceDate >= DATEADD(MONTH, @MonthsBack, GETDATE())
              AND bc.ServiceDate <= GETDATE()
              AND bc.ServiceDate >= @MinDate
            GROUP BY 
                bc.ClaimId, bc.ServiceDate, bc.CompanyID,
                bcd.CarrierId, bcd.CarrierName, bcd.PlanId, bcd.PlanName, bcd.OfficeNum,
                bcd.PatientDob, bcd.PatientSex
            HAVING SUM(ABS(ISNULL(ar.InsAR, 0)) + ABS(ISNULL(ar.PatAR, 0))) = 0";

        using var connection = new SqlConnection(_connectionString);
        Console.WriteLine($"Querying up to {maxLimit:N0} fully paid claims from last {monthsBack} months (timeout: {timeout}s)...");
        return (await connection.QueryAsync<FullyPaidClaim>(sql, new
        {
            MonthsBack = -monthsBack,
            MinDate = minDate
        }, commandTimeout: timeout)).ToList();
    }

    static async Task<List<LineItemFeature>> ExtractLineItemFeaturesAsync(List<int> claimIds)
    {
        if (!claimIds.Any()) return new List<LineItemFeature>();

        const string sql = @"
            SELECT 
                li.LineItemId,
                li.ClaimId,
                bld.ProcedureCode,
                
                ISNULL(SUM(CASE WHEN bt.TransTypeId = 1 THEN bt.Amount ELSE 0 END), 0) AS FinalInsPayment,
                ISNULL(SUM(CASE WHEN bt.TransTypeId = 2 THEN bt.Amount ELSE 0 END), 0) AS FinalPatPayment,
                ISNULL(SUM(CASE WHEN bt.TransTypeId IN (3,4,5) THEN bt.Amount ELSE 0 END), 0) AS FinalAdjustment,
                
                ISNULL(SUM(CASE WHEN bt.TransTypeId = 1 THEN bt.Amount ELSE 0 END), 0) AS InsPaymentVariance,
                ISNULL(SUM(CASE WHEN bt.TransTypeId = 2 THEN bt.Amount ELSE 0 END), 0) AS PatPaymentVariance
            FROM BillingClaimLineItem li WITH (NOLOCK)
            INNER JOIN BillingLineDetails bld WITH (NOLOCK) ON bld.LineItemId = li.LineItemId AND bld.IsCurrent = 1
            LEFT JOIN BillingTransaction bt WITH (NOLOCK) ON bt.LineItemId = li.LineItemId
            WHERE li.ClaimId IN @ClaimIds
            GROUP BY 
                li.LineItemId, li.ClaimId,
                bld.ProcedureCode";

        var results = new List<LineItemFeature>();
        var batchSize = int.Parse(_config!["FeatureExtraction:BatchSize"] ?? "5000");
        var timeout = int.Parse(_config!["FeatureExtraction:CommandTimeoutSeconds"] ?? "600");

        using var connection = new SqlConnection(_connectionString);
        
        for (int i = 0; i < claimIds.Count; i += batchSize)
        {
            var batch = claimIds.Skip(i).Take(batchSize).ToList();
            Console.WriteLine($"  Processing batch {i / batchSize + 1} ({batch.Count} claims)...");
            
            var batchResults = await connection.QueryAsync<LineItemFeature>(sql, new { ClaimIds = batch }, commandTimeout: timeout);
            results.AddRange(batchResults);
        }

        return results;
    }

    static async Task<List<CarrierPlanStats>> CalculateCarrierStatsAsync(List<LineItemFeature> lineItems)
    {
        // Group by carrier, plan, procedure code
        var stats = lineItems
            .Where(li => !string.IsNullOrWhiteSpace(li.ProcedureCode))
            .GroupBy(li => new { li.ProcedureCode, li.PlaceOfService })
            .Select(g => new CarrierPlanStats
            {
                ProcedureCode = g.Key.ProcedureCode,
                PlaceOfService = g.Key.PlaceOfService,
                ClaimCount = g.Select(x => x.ClaimId).Distinct().Count(),
                LineItemCount = g.Count(),
                AvgChargeAmount = g.Average(x => x.InitialChargeAmount ?? 0),
                AvgFinalInsPayment = g.Average(x => x.FinalInsPayment),
                AvgFinalPatPayment = g.Average(x => x.FinalPatPayment),
                AvgCopay = g.Average(x => x.InitialCopay ?? 0),
                StdDevInsPayment = CalculateStdDev(g.Select(x => x.FinalInsPayment).ToList()),
                InsPaymentRate = g.Average(x => (x.InitialChargeAmount ?? 0) > 0 ? x.FinalInsPayment / (decimal)(x.InitialChargeAmount ?? 1) * 100 : 0),
                PatPaymentRate = g.Average(x => (x.InitialChargeAmount ?? 0) > 0 ? x.FinalPatPayment / (decimal)(x.InitialChargeAmount ?? 1) * 100 : 0),
                AvgInsPaymentVariance = g.Average(x => x.InsPaymentVariance),
                HighVarianceCount = g.Count(x => Math.Abs(x.InsPaymentVariance / (decimal)(x.InitialChargeAmount ?? 1)) > 0.2m)
            })
            .Where(s => s.ClaimCount >= 5)  // Minimum sample size
            .OrderByDescending(s => s.ClaimCount)
            .ToList();

        return await Task.FromResult(stats);
    }

    static decimal CalculateStdDev(List<decimal> values)
    {
        if (values.Count < 2) return 0;
        var avg = values.Average();
        var sumOfSquares = values.Sum(v => (v - avg) * (v - avg));
        return (decimal)Math.Sqrt((double)(sumOfSquares / (values.Count - 1)));
    }

    static async Task SaveToCsvAsync<T>(List<T> data, string filePath)
    {
        using var writer = new StreamWriter(filePath);
        using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);
        await csv.WriteRecordsAsync(data);
    }

    static void PrintTopCarriers(List<FullyPaidClaim> claims)
    {
        Console.WriteLine("\n=== Top 10 Carriers by Claim Volume ===");
        var topCarriers = claims
            .GroupBy(c => c.CarrierName)
            .Select(g => new { Carrier = g.Key ?? "Unknown", Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .Take(10);

        Console.WriteLine($"\n{"Carrier",-40} {"Claims",10}");
        Console.WriteLine(new string('-', 52));
        foreach (var carrier in topCarriers)
        {
            Console.WriteLine($"{carrier.Carrier,-40} {carrier.Count,10:N0}");
        }
    }

    static void PrintDataQualityMetrics(List<LineItemFeature> lineItems)
    {
        Console.WriteLine("\n=== Data Quality Metrics ===");
        
        var total = lineItems.Count;
        var missingProcCode = lineItems.Count(li => string.IsNullOrWhiteSpace(li.ProcedureCode));
        var zeroCharge = lineItems.Count(li => (li.InitialChargeAmount ?? 0) == 0);
        var highVariance = lineItems.Count(li => Math.Abs(li.InsPaymentVariance / (decimal)(li.InitialChargeAmount ?? 1)) > 0.3m);

        Console.WriteLine($"\nTotal Line Items: {total:N0}");
        Console.WriteLine($"Missing Procedure Code: {missingProcCode:N0} ({(double)missingProcCode / total * 100:N1}%)");
        Console.WriteLine($"Zero Charge Amount: {zeroCharge:N0} ({(double)zeroCharge / total * 100:N1}%)");
        Console.WriteLine($"High Variance (>30%): {highVariance:N0} ({(double)highVariance / total * 100:N1}%)");
    }
}

// Data models
public class FullyPaidClaim
{
    public int ClaimId { get; set; }
    public DateTime ServiceDate { get; set; }
    public string? CompanyId { get; set; }
    public string? CarrierId { get; set; }
    public string? CarrierName { get; set; }
    public int? PlanId { get; set; }
    public string? PlanName { get; set; }
    public string? OfficeNum { get; set; }
    public int? PatientAge { get; set; }
    public string? PatientSex { get; set; }
    public int TotalLineItems { get; set; }
    public decimal? TotalCharges { get; set; }
    public decimal TotalInsAR { get; set; }
    public decimal TotalPatAR { get; set; }
}

public class LineItemFeature
{
    public int LineItemId { get; set; }
    public int ClaimId { get; set; }
    public string? ProcedureCode { get; set; }
    public string? ModifierCode1 { get; set; }
    public string? ModifierCode2 { get; set; }
    public string? PlaceOfService { get; set; }
    public string? DiagnosisPointer { get; set; }
    
    public decimal? InitialChargeAmount { get; set; }
    public decimal? InitialAllowance { get; set; }
    public decimal? InitialCopay { get; set; }
    public decimal? InitialInsDiscount { get; set; }
    
    public decimal FinalInsPayment { get; set; }
    public decimal FinalPatPayment { get; set; }
    public decimal FinalAdjustment { get; set; }
    
    public decimal InsPaymentVariance { get; set; }
    public decimal PatPaymentVariance { get; set; }
}

public class CarrierPlanStats
{
    public string? ProcedureCode { get; set; }
    public string? PlaceOfService { get; set; }
    public int ClaimCount { get; set; }
    public int LineItemCount { get; set; }
    public decimal AvgChargeAmount { get; set; }
    public decimal AvgFinalInsPayment { get; set; }
    public decimal AvgFinalPatPayment { get; set; }
    public decimal AvgCopay { get; set; }
    public decimal StdDevInsPayment { get; set; }
    public decimal InsPaymentRate { get; set; }
    public decimal PatPaymentRate { get; set; }
    public decimal AvgInsPaymentVariance { get; set; }
    public int HighVarianceCount { get; set; }
}
