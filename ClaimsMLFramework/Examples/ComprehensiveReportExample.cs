using Microsoft.Extensions.Logging;
using System.Text.Json;
using ClaimsMLFramework.Application.Engines;
using ClaimsMLFramework.Application.Managers;
using ClaimsMLFramework.Infrastructure.Accessors;

namespace ClaimsMLFramework.Examples;

/// <summary>
/// Example: Generating comprehensive insights report
/// </summary>
public static class ComprehensiveReportExample
{
    public static async Task RunAsync(string connectionString, ILogger logger)
    {
        Console.WriteLine("=== COMPREHENSIVE INSIGHTS REPORT ===\n");

        // Setup infrastructure
        var loggerFactory = LoggerFactory.Create(b => b.AddConsole().SetMinimumLevel(LogLevel.Warning));
        
        var claimAccessor = new ClaimInfoAccessor(
            connectionString, 
            loggerFactory.CreateLogger<ClaimInfoAccessor>());
        
        var serviceAccessor = new ClaimServiceAccessor(
            connectionString,
            loggerFactory.CreateLogger<ClaimServiceAccessor>());

        var analysisEngine = new ClaimAnalysisEngine(
            claimAccessor,
            serviceAccessor,
            loggerFactory.CreateLogger<ClaimAnalysisEngine>());

        var predictionEngine = new ClaimPredictionEngine(
            claimAccessor,
            serviceAccessor,
            loggerFactory.CreateLogger<ClaimPredictionEngine>());

        var manager = new ClaimMLManager(
            analysisEngine,
            predictionEngine,
            loggerFactory.CreateLogger<ClaimMLManager>());

        // Generate report for last 30 days (analysis) and last 90 days (training)
        var today = DateTime.Today;
        var analysisStart = today.AddDays(-30);
        var trainingStart = today.AddDays(-90);

        Console.WriteLine("Generating comprehensive insights report...");
        Console.WriteLine($"Analysis Period: {analysisStart:yyyy-MM-dd} to {today:yyyy-MM-dd}");
        Console.WriteLine($"Training Period: {trainingStart:yyyy-MM-dd} to {today:yyyy-MM-dd}");
        Console.WriteLine("Please wait...\n");

        var reportResult = await manager.GenerateInsightsReportAsync(
            analysisStart, today,
            trainingStart, today);

        if (!reportResult.IsSuccess || reportResult.Data == null)
        {
            Console.WriteLine($"Error generating report: {reportResult.ErrorMessage}");
            return;
        }

        var report = reportResult.Data;

        // Display executive summary
        Console.WriteLine(report.Summary);

        // Export detailed results to JSON
        var outputPath = "/Users/daviwa2@vsp.com/Claims Assistant/claims_insights_report.json";
        
        var jsonOptions = new JsonSerializerOptions 
        { 
            WriteIndented = true,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        var reportData = new
        {
            report.GeneratedDate,
            Analysis = new
            {
                report.Analysis.PaymentPatterns,
                // TopProcedures = report.Analysis.ProcedureAnalysis.TopProceduresByVolume.Take(20),
                TopAnomalies = report.Analysis.Anomalies.Anomalies.Take(50)
            },
            ModelPerformance = new
            {
                PaymentModel = new
                {
                    report.Models.PaymentPredictionModel.TrainingRecords,
                    report.Models.PaymentPredictionModel.RSquared,
                    report.Models.PaymentPredictionModel.MeanAbsoluteError,
                    report.Models.PaymentPredictionModel.RootMeanSquaredError
                },
                DenialModel = new
                {
                    report.Models.DenialRiskModel.TrainingRecords,
                    report.Models.DenialRiskModel.Accuracy,
                    report.Models.DenialRiskModel.AreaUnderRocCurve
                }
            }
        };

        var json = JsonSerializer.Serialize(reportData, jsonOptions);
        await File.WriteAllTextAsync(outputPath, json);

        Console.WriteLine($"\n✓ Detailed report exported to: {outputPath}");
        Console.WriteLine("\n=== REPORT GENERATION COMPLETE ===\n");
    }
}
