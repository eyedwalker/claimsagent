using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Dapper;
using UnpaidClaimAnalyzer.Models;
using UnpaidClaimAnalyzer.Services;

Console.WriteLine("╔══════════════════════════════════════════════════════════════╗");
Console.WriteLine("║         UNPAID CLAIM ANALYZER - Phase 1                     ║");
Console.WriteLine("║         AI-Powered Claim Correction Discovery               ║");
Console.WriteLine("╚══════════════════════════════════════════════════════════════╝");
Console.WriteLine();

// Load Configuration
var configuration = new ConfigurationBuilder()
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

var connectionString = configuration.GetConnectionString("BillingDb")!;
var minOutstanding = configuration.GetValue<decimal>("AnalysisSettings:MinimumOutstandingAR");
var minAgeDays = configuration.GetValue<int>("AnalysisSettings:MinimumAgeDays");
var maxClaims = configuration.GetValue<int>("AnalysisSettings:MaxClaimsToAnalyze");
var outputDir = configuration.GetValue<string>("AnalysisSettings:OutputDirectory")!;

// Create output directory
Directory.CreateDirectory(outputDir);

Console.WriteLine($"[1/5] Configuration Loaded");
Console.WriteLine($"      Min AR: ${minOutstanding:F2} | Min Age: {minAgeDays} days | Max Claims: {maxClaims:N0}");
Console.WriteLine();

// Step 1: Query Unpaid Claims
Console.WriteLine($"[2/5] Querying unpaid claims from database...");

var claimDetector = new UnpaidClaimDetector(connectionString);
var unpaidClaims = await claimDetector.GetUnpaidClaimsAsync(
    minOutstanding, 
    minAgeDays, 
    maxClaims
);

Console.WriteLine($"      ✓ Found {unpaidClaims.Count:N0} unpaid/partial claims");
Console.WriteLine($"      ✓ Total Outstanding AR: ${unpaidClaims.Sum(c => c.OutstandingAR):N2}");
Console.WriteLine();

// Export raw claims to CSV
var claimsFile = Path.Combine(outputDir, $"unpaid_claims_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
await ExportToCsvAsync(unpaidClaims, claimsFile);
Console.WriteLine($"      ✓ Exported to: {claimsFile}");
Console.WriteLine();

// Step 2: Run ML Predictions (via Python service)
Console.WriteLine($"[3/5] Running ML predictions...");
Console.WriteLine($"      (This will call Python ML service with trained models)");

var pythonServiceUrl = configuration.GetValue<string>("AnalysisSettings:PythonServiceUrl");
var predictorService = new ClaimPredictorService(pythonServiceUrl!);

List<PredictionResult> predictions;
try
{
    predictions = await predictorService.GetPredictionsAsync(unpaidClaims);
    Console.WriteLine($"      ✓ Generated {predictions.Count:N0} predictions");
}
catch (Exception ex)
{
    Console.WriteLine($"      ⚠️  Python service not available: {ex.Message}");
    Console.WriteLine($"      ℹ️  Using historical averages as fallback...");
    predictions = GenerateFallbackPredictions(unpaidClaims);
}

Console.WriteLine();

// Step 3: Detect Discrepancies
Console.WriteLine($"[4/5] Analyzing payment discrepancies...");

var discrepancyAnalyzer = new DiscrepancyAnalyzer();
var discrepancies = discrepancyAnalyzer.AnalyzeDiscrepancies(unpaidClaims, predictions);

Console.WriteLine($"      ✓ Identified {discrepancies.Count:N0} claims with significant discrepancies");
Console.WriteLine($"      ✓ Potential recovery: ${discrepancies.Sum(d => d.TotalGap):N2}");
Console.WriteLine();

// Export discrepancies
var discrepanciesFile = Path.Combine(outputDir, $"claim_discrepancies_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
await ExportDiscrepanciesToCsvAsync(discrepancies, discrepanciesFile);
Console.WriteLine($"      ✓ Exported to: {discrepanciesFile}");
Console.WriteLine();

// Step 4: Generate Summary Report
Console.WriteLine($"[5/5] Generating analysis summary...");

var summary = GenerateSummary(unpaidClaims, discrepancies);
PrintSummary(summary);

var summaryFile = Path.Combine(outputDir, $"analysis_summary_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
await WriteSummaryToFileAsync(summary, summaryFile, discrepancies);
Console.WriteLine($"      ✓ Summary saved to: {summaryFile}");
Console.WriteLine();

Console.WriteLine("╔══════════════════════════════════════════════════════════════╗");
Console.WriteLine("║                   ANALYSIS COMPLETE                          ║");
Console.WriteLine("╚══════════════════════════════════════════════════════════════╝");
Console.WriteLine();
Console.WriteLine("Next Steps:");
Console.WriteLine("  1. Review the discrepancies CSV for high-priority claims");
Console.WriteLine("  2. Start Python prediction service for ML-powered analysis");
Console.WriteLine("  3. Build AI Agent UI to review and approve corrections");
Console.WriteLine();

// Helper Methods
static List<PredictionResult> GenerateFallbackPredictions(List<UnpaidClaimRecord> claims)
{
    return claims.Select(c => new PredictionResult
    {
        ClaimId = c.ClaimId,
        LineItemId = c.LineItemId,
        PredictedInsPayment = c.AvgFinalInsPayment ?? c.AllowedAmount * 0.8m,
        PredictedPatPayment = c.AvgFinalPatPayment ?? c.AllowedAmount * 0.2m,
        Confidence = 0.50m,
        Model = "Historical Average"
    }).ToList();
}

static AnalysisSummary GenerateSummary(List<UnpaidClaimRecord> claims, List<ClaimDiscrepancy> discrepancies)
{
    var highPriority = discrepancies.Where(d => d.CorrectabilityScore >= 0.80m).ToList();
    var mediumPriority = discrepancies.Where(d => d.CorrectabilityScore >= 0.50m && d.CorrectabilityScore < 0.80m).ToList();
    var lowPriority = discrepancies.Where(d => d.CorrectabilityScore < 0.50m).ToList();

    return new AnalysisSummary
    {
        AnalysisDate = DateTime.Now,
        TotalClaimsAnalyzed = claims.Count,
        ClaimsWithDiscrepancies = discrepancies.Count,
        TotalOutstandingAR = claims.Sum(c => c.OutstandingAR),
        TotalPotentialRecovery = discrepancies.Sum(d => d.TotalGap),
        HighPriorityCount = highPriority.Count,
        MediumPriorityCount = mediumPriority.Count,
        LowPriorityCount = lowPriority.Count,
        IssueTypeBreakdown = discrepancies
            .GroupBy(d => d.IssueType ?? "Unknown")
            .ToDictionary(g => g.Key, g => g.Count()),
        CarrierARBreakdown = claims
            .GroupBy(c => c.CarrierName ?? "Unknown")
            .ToDictionary(g => g.Key, g => g.Sum(c => c.OutstandingAR))
    };
}

static void PrintSummary(AnalysisSummary summary)
{
    Console.WriteLine("═══════════════════════════════════════════════════════════════");
    Console.WriteLine($"  Analysis Date: {summary.AnalysisDate:yyyy-MM-dd HH:mm:ss}");
    Console.WriteLine("═══════════════════════════════════════════════════════════════");
    Console.WriteLine();
    Console.WriteLine($"  Total Claims Analyzed:     {summary.TotalClaimsAnalyzed,10:N0}");
    Console.WriteLine($"  Claims with Discrepancies: {summary.ClaimsWithDiscrepancies,10:N0}");
    Console.WriteLine($"  Total Outstanding AR:      {summary.TotalOutstandingAR,10:C}");
    Console.WriteLine($"  Potential Recovery:        {summary.TotalPotentialRecovery,10:C}");
    Console.WriteLine();
    Console.WriteLine("  Priority Breakdown:");
    Console.WriteLine($"    🔴 High   (>80% fixable):  {summary.HighPriorityCount,10:N0}");
    Console.WriteLine($"    🟡 Medium (50-80%):        {summary.MediumPriorityCount,10:N0}");
    Console.WriteLine($"    ⚪ Low    (<50%):          {summary.LowPriorityCount,10:N0}");
    Console.WriteLine();
    Console.WriteLine("  Top Issue Types:");
    foreach (var issue in summary.IssueTypeBreakdown.OrderByDescending(kv => kv.Value).Take(5))
    {
        Console.WriteLine($"    - {issue.Key,-30} {issue.Value,6:N0} claims");
    }
    Console.WriteLine();
    Console.WriteLine("  Top Carriers by AR:");
    foreach (var carrier in summary.CarrierARBreakdown.OrderByDescending(kv => kv.Value).Take(5))
    {
        Console.WriteLine($"    - {carrier.Key,-30} {carrier.Value,10:C}");
    }
    Console.WriteLine();
}

static async Task ExportToCsvAsync(List<UnpaidClaimRecord> claims, string filePath)
{
    using var writer = new StreamWriter(filePath);
    
    // Header
    await writer.WriteLineAsync("ClaimId,LineItemId,ClaimNumber,ServiceDate,DaysOutstanding,CarrierName,PlanName,ProcedureCode,Modifiers,ChargeAmount,AllowedAmount,ActualInsPayment,ActualPatPayment,OutstandingAR");
    
    // Data
    foreach (var claim in claims)
    {
        await writer.WriteLineAsync($"{claim.ClaimId},{claim.LineItemId},{claim.ClaimNumber},{claim.ServiceDate:yyyy-MM-dd},{claim.DaysOutstanding},{claim.CarrierName},{claim.PlanName},{claim.ProcedureCode},{claim.Modifiers},{claim.ChargeAmount},{claim.AllowedAmount},{claim.ActualInsPayment},{claim.ActualPatPayment},{claim.OutstandingAR}");
    }
}

static async Task ExportDiscrepanciesToCsvAsync(List<ClaimDiscrepancy> discrepancies, string filePath)
{
    using var writer = new StreamWriter(filePath);
    
    // Header
    await writer.WriteLineAsync("ClaimId,LineItemId,ClaimNumber,ServiceDate,DaysOutstanding,CarrierName,ProcedureCode,Modifiers,ActualInsPayment,PredictedInsPayment,InsPaymentGap,ActualPatPayment,PredictedPatPayment,PatPaymentGap,TotalGap,OutstandingAR,IssueType,CorrectabilityScore,SuggestedAction");
    
    // Data
    foreach (var disc in discrepancies.OrderByDescending(d => d.CorrectabilityScore))
    {
        await writer.WriteLineAsync($"{disc.ClaimId},{disc.LineItemId},{disc.ClaimNumber},{disc.ServiceDate:yyyy-MM-dd},{disc.DaysOutstanding},{disc.CarrierName},{disc.ProcedureCode},{disc.Modifiers},{disc.ActualInsPayment},{disc.PredictedInsPayment},{disc.InsPaymentGap},{disc.ActualPatPayment},{disc.PredictedPatPayment},{disc.PatPaymentGap},{disc.TotalGap},{disc.OutstandingAR},{disc.IssueType},{disc.CorrectabilityScore:F2},{disc.SuggestedAction}");
    }
}

static async Task WriteSummaryToFileAsync(AnalysisSummary summary, string filePath, List<ClaimDiscrepancy> discrepancies)
{
    using var writer = new StreamWriter(filePath);
    
    await writer.WriteLineAsync("═══════════════════════════════════════════════════════════════");
    await writer.WriteLineAsync("  UNPAID CLAIM ANALYSIS SUMMARY");
    await writer.WriteLineAsync($"  Analysis Date: {summary.AnalysisDate:yyyy-MM-dd HH:mm:ss}");
    await writer.WriteLineAsync("═══════════════════════════════════════════════════════════════");
    await writer.WriteLineAsync();
    await writer.WriteLineAsync($"Total Claims Analyzed:     {summary.TotalClaimsAnalyzed:N0}");
    await writer.WriteLineAsync($"Claims with Discrepancies: {summary.ClaimsWithDiscrepancies:N0}");
    await writer.WriteLineAsync($"Total Outstanding AR:      ${summary.TotalOutstandingAR:N2}");
    await writer.WriteLineAsync($"Potential Recovery:        ${summary.TotalPotentialRecovery:N2}");
    await writer.WriteLineAsync();
    await writer.WriteLineAsync("Priority Breakdown:");
    await writer.WriteLineAsync($"  High Priority   (>80% fixable):  {summary.HighPriorityCount:N0}");
    await writer.WriteLineAsync($"  Medium Priority (50-80%):        {summary.MediumPriorityCount:N0}");
    await writer.WriteLineAsync($"  Low Priority    (<50%):          {summary.LowPriorityCount:N0}");
    await writer.WriteLineAsync();
    await writer.WriteLineAsync("Issue Type Breakdown:");
    foreach (var issue in summary.IssueTypeBreakdown.OrderByDescending(kv => kv.Value))
    {
        await writer.WriteLineAsync($"  {issue.Key,-30} {issue.Value,6:N0} claims");
    }
    await writer.WriteLineAsync();
    await writer.WriteLineAsync("Carrier AR Breakdown:");
    foreach (var carrier in summary.CarrierARBreakdown.OrderByDescending(kv => kv.Value))
    {
        await writer.WriteLineAsync($"  {carrier.Key,-30} ${carrier.Value:N2}");
    }
    await writer.WriteLineAsync();
    await writer.WriteLineAsync("═══════════════════════════════════════════════════════════════");
    await writer.WriteLineAsync("  TOP 20 HIGH-PRIORITY CLAIMS FOR REVIEW");
    await writer.WriteLineAsync("═══════════════════════════════════════════════════════════════");
    await writer.WriteLineAsync();
    
    var topClaims = discrepancies
        .OrderByDescending(d => d.CorrectabilityScore)
        .ThenByDescending(d => d.TotalGap)
        .Take(20);
    
    foreach (var claim in topClaims)
    {
        await writer.WriteLineAsync($"Claim #{claim.ClaimNumber} (ID: {claim.ClaimId})");
        await writer.WriteLineAsync($"  Carrier: {claim.CarrierName}");
        await writer.WriteLineAsync($"  Procedure: {claim.ProcedureCode} {claim.Modifiers}");
        await writer.WriteLineAsync($"  Service Date: {claim.ServiceDate:yyyy-MM-dd} ({claim.DaysOutstanding} days old)");
        await writer.WriteLineAsync($"  Expected Payment: ${claim.PredictedInsPayment:F2}");
        await writer.WriteLineAsync($"  Actual Payment: ${claim.ActualInsPayment:F2}");
        await writer.WriteLineAsync($"  Gap: ${claim.TotalGap:F2}");
        await writer.WriteLineAsync($"  Issue: {claim.IssueType}");
        await writer.WriteLineAsync($"  Fixability: {claim.CorrectabilityScore:P0}");
        await writer.WriteLineAsync($"  Action: {claim.SuggestedAction}");
        await writer.WriteLineAsync();
    }
}
