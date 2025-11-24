using Microsoft.Extensions.Logging;
using ClaimsMLFramework.Application.Engines;
using ClaimsMLFramework.Application.Managers;
using ClaimsMLFramework.Infrastructure.Accessors;

namespace ClaimsMLFramework.Examples;

/// <summary>
/// Example: Running comprehensive claims analysis
/// </summary>
public static class AnalysisExample
{
    public static async Task RunAsync(string connectionString, ILogger logger)
    {
        Console.WriteLine("=== CLAIMS ANALYSIS EXAMPLE ===\n");

        // Setup accessors
        var claimAccessor = new ClaimInfoAccessor(
            connectionString, 
            LoggerFactory.Create(b => b.AddConsole()).CreateLogger<ClaimInfoAccessor>());
        
        var serviceAccessor = new ClaimServiceAccessor(
            connectionString,
            LoggerFactory.Create(b => b.AddConsole()).CreateLogger<ClaimServiceAccessor>());

        // Setup engines
        var analysisEngine = new ClaimAnalysisEngine(
            claimAccessor,
            serviceAccessor,
            LoggerFactory.Create(b => b.AddConsole()).CreateLogger<ClaimAnalysisEngine>());

        // Analyze last 30 days
        var endDate = DateTime.Today;
        var startDate = endDate.AddDays(-30);

        Console.WriteLine($"Analyzing claims from {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}\n");

        // 1. Payment Pattern Analysis
        Console.WriteLine("1. Payment Pattern Analysis");
        Console.WriteLine("   " + new string('-', 50));
        var paymentResult = await analysisEngine.AnalyzePaymentPatternsAsync(startDate, endDate);
        
        if (paymentResult.IsSuccess && paymentResult.Data != null)
        {
            var p = paymentResult.Data;
            Console.WriteLine($"   Total Claims: {p.TotalClaims:N0}");
            Console.WriteLine($"   Paid Claims: {p.PaidClaims:N0}");
            Console.WriteLine($"   Payment Rate: {p.PaymentRate:F2}%");
            Console.WriteLine($"   Avg Charge: ${p.AvgChargeAmount:N2}");
            Console.WriteLine($"   Avg Payment: ${p.AvgPaymentAmount:N2}");
            Console.WriteLine($"   Payment/Charge Ratio: {p.PaymentToChargeRatio:F2}%\n");
        }
        else
        {
            Console.WriteLine($"   Error: {paymentResult.ErrorMessage}\n");
        }

        // 2. Procedure Analysis
        // Console.WriteLine("2. Top Procedures by Volume");
        // Console.WriteLine("   " + new string('-', 50));
        // var procResult = await analysisEngine.AnalyzeProceduresAsync(10);
        // if (procResult.IsSuccess && procResult.Data != null)
        // {
        //     Console.WriteLine($"   {"Code",-15} {"Volume",-10} {"Avg Charge",-15} {"Reimb %",-10}");
        //     Console.WriteLine("   " + new string('-', 50));
            
        //     foreach (var proc in procResult.Data.TopProceduresByVolume.Take(5))
        //     {
        //         Console.WriteLine($"   {proc.ProcedureCode,-15} {proc.Volume,-10:N0} ${proc.AvgChargeAmount,-14:N2} {proc.ReimbursementRate,-10:F2}%");
        //     }
        //     Console.WriteLine();
        // }
        // else
        // {
        //     Console.WriteLine($"   Error: {procResult.ErrorMessage}\n");
        // }
        Console.WriteLine("2. Top Procedures by Volume");
        Console.WriteLine("   " + new string('-', 50));
        // var procResult = await analysisEngine.AnalyzeProceduresAsync(10);
        // Feature not yet implemented
        Console.WriteLine("   (Feature not yet implemented)\n");

        // 3. Anomaly Detection
        Console.WriteLine("3. Anomaly Detection");
        Console.WriteLine("   " + new string('-', 50));
        var anomalyResult = await analysisEngine.DetectAnomaliesAsync(startDate, endDate);
        
        if (anomalyResult.IsSuccess && anomalyResult.Data != null)
        {
            var a = anomalyResult.Data;
            Console.WriteLine($"   Total Analyzed: {a.TotalClaimsAnalyzed:N0}");
            Console.WriteLine($"   Anomalies Found: {a.AnomaliesDetected:N0} ({a.AnomalyPercentage:F2}%)");
            Console.WriteLine($"   Mean Amount: ${a.Mean:N2}");
            Console.WriteLine($"   Std Deviation: ${a.StandardDeviation:N2}");
            Console.WriteLine($"   Normal Range: ${a.LowerBound:N2} - ${a.UpperBound:N2}");
            
            if (a.Anomalies.Any())
            {
                Console.WriteLine($"\n   Top 5 Anomalies:");
                Console.WriteLine($"   {"Claim ID",-12} {"Type",-15} {"Amount",-15} {"Deviation",-15}");
                Console.WriteLine("   " + new string('-', 57));
                
                foreach (var anomaly in a.Anomalies.OrderByDescending(x => x.DeviationFromMean).Take(5))
                {
                    Console.WriteLine($"   {anomaly.ClaimId,-12} {anomaly.AnomalyType,-15} ${anomaly.ChargeAmount,-14:N2} ${anomaly.DeviationFromMean,-14:N2}");
                }
            }
        }
        else
        {
            Console.WriteLine($"   Error: {anomalyResult.ErrorMessage}");
        }

        Console.WriteLine("\n=== ANALYSIS COMPLETE ===\n");
    }
}
