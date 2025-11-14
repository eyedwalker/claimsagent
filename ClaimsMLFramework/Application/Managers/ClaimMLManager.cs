using Microsoft.Extensions.Logging;
using ClaimsMLFramework.Application.Engines;
using ClaimsMLFramework.Domain.Results;

namespace ClaimsMLFramework.Application.Managers;

/// <summary>
/// Manager orchestrating claims ML workflows
/// Coordinates multiple engines for complex business processes
/// </summary>
public class ClaimMLManager
{
    private readonly ClaimAnalysisEngine _analysisEngine;
    private readonly ClaimPredictionEngine _predictionEngine;
    private readonly ILogger<ClaimMLManager> _logger;

    public ClaimMLManager(
        ClaimAnalysisEngine analysisEngine,
        ClaimPredictionEngine predictionEngine,
        ILogger<ClaimMLManager> logger)
    {
        _analysisEngine = analysisEngine;
        _predictionEngine = predictionEngine;
        _logger = logger;
    }

    /// <summary>
    /// Performs comprehensive claims analysis including patterns, procedures, and anomalies
    /// </summary>
    public async Task<Result<ComprehensiveClaimAnalysis>> PerformComprehensiveAnalysisAsync(
        DateTime startDate,
        DateTime endDate)
    {
        _logger.LogInformation("Starting comprehensive analysis from {StartDate} to {EndDate}", 
            startDate, endDate);

        try
        {
            // Run all analyses in parallel
            var paymentPatternsTask = _analysisEngine.AnalyzePaymentPatternsAsync(startDate, endDate);
            var officeAnalysisTask = _analysisEngine.AnalyzeOfficesAsync(50);
            var anomalyDetectionTask = _analysisEngine.DetectAnomaliesAsync(startDate, endDate);

            await Task.WhenAll(paymentPatternsTask, officeAnalysisTask, anomalyDetectionTask);

            var paymentPatterns = await paymentPatternsTask;
            var officeAnalysis = await officeAnalysisTask;
            var anomalies = await anomalyDetectionTask;

            // Check if all analyses succeeded
            if (!paymentPatterns.IsSuccess)
            {
                return Result<ComprehensiveClaimAnalysis>.Failure(
                    $"Payment pattern analysis failed: {paymentPatterns.ErrorMessage}");
            }

            if (!officeAnalysis.IsSuccess)
            {
                return Result<ComprehensiveClaimAnalysis>.Failure(
                    $"Office analysis failed: {officeAnalysis.ErrorMessage}");
            }

            if (!anomalies.IsSuccess)
            {
                return Result<ComprehensiveClaimAnalysis>.Failure(
                    $"Anomaly detection failed: {anomalies.ErrorMessage}");
            }

            var result = new ComprehensiveClaimAnalysis
            {
                PaymentPatterns = paymentPatterns.Data!,
                OfficeAnalysis = officeAnalysis.Data!,
                Anomalies = anomalies.Data!,
                AnalysisDate = DateTime.UtcNow,
                DateRange = new DateRange { Start = startDate, End = endDate }
            };

            _logger.LogInformation("Comprehensive analysis completed successfully");
            return Result<ComprehensiveClaimAnalysis>.Success(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error performing comprehensive analysis");
            return Result<ComprehensiveClaimAnalysis>.Failure(
                $"Analysis failed: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Builds and trains all ML models for claims prediction
    /// </summary>
    public async Task<Result<MLModelSuite>> BuildMLModelSuiteAsync(
        DateTime trainingStartDate,
        DateTime trainingEndDate,
        int maxTrainingRows = 50000)
    {
        _logger.LogInformation("Building ML model suite with data from {StartDate} to {EndDate}", 
            trainingStartDate, trainingEndDate);

        try
        {
            // Train payment prediction model
            var paymentModelResult = await _predictionEngine.TrainPaymentPredictionModelAsync(
                trainingStartDate, trainingEndDate, maxTrainingRows);

            if (!paymentModelResult.IsSuccess)
            {
                return Result<MLModelSuite>.Failure(
                    $"Payment model training failed: {paymentModelResult.ErrorMessage}");
            }

            // Train denial risk model
            var denialModelResult = await _predictionEngine.TrainDenialRiskModelAsync(
                trainingStartDate, trainingEndDate, maxTrainingRows);

            if (!denialModelResult.IsSuccess)
            {
                return Result<MLModelSuite>.Failure(
                    $"Denial risk model training failed: {denialModelResult.ErrorMessage}");
            }

            var suite = new MLModelSuite
            {
                PaymentPredictionModel = paymentModelResult.Data!,
                DenialRiskModel = denialModelResult.Data!,
                TrainingDataRange = new DateRange 
                { 
                    Start = trainingStartDate, 
                    End = trainingEndDate 
                },
                CreatedDate = DateTime.UtcNow
            };

            _logger.LogInformation("ML model suite built successfully");
            return Result<MLModelSuite>.Success(suite);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error building ML model suite");
            return Result<MLModelSuite>.Failure($"Model building failed: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Generates comprehensive insights report combining analysis and predictions
    /// </summary>
    public async Task<Result<ClaimInsightsReport>> GenerateInsightsReportAsync(
        DateTime analysisStartDate,
        DateTime analysisEndDate,
        DateTime trainingStartDate,
        DateTime trainingEndDate)
    {
        _logger.LogInformation("Generating comprehensive insights report");

        try
        {
            // Run analysis and model training in parallel
            var analysisTask = PerformComprehensiveAnalysisAsync(analysisStartDate, analysisEndDate);
            var modelTask = BuildMLModelSuiteAsync(trainingStartDate, trainingEndDate);

            await Task.WhenAll(analysisTask, modelTask);

            var analysis = await analysisTask;
            var models = await modelTask;

            if (!analysis.IsSuccess)
            {
                return Result<ClaimInsightsReport>.Failure(
                    $"Analysis failed: {analysis.ErrorMessage}");
            }

            if (!models.IsSuccess)
            {
                return Result<ClaimInsightsReport>.Failure(
                    $"Model building failed: {models.ErrorMessage}");
            }

            var report = new ClaimInsightsReport
            {
                Analysis = analysis.Data!,
                Models = models.Data!,
                GeneratedDate = DateTime.UtcNow,
                Summary = GenerateExecutiveSummary(analysis.Data!, models.Data!)
            };

            _logger.LogInformation("Insights report generated successfully");
            return Result<ClaimInsightsReport>.Success(report);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating insights report");
            return Result<ClaimInsightsReport>.Failure(
                $"Report generation failed: {ex.Message}", ex);
        }
    }

    private static string GenerateExecutiveSummary(
        ComprehensiveClaimAnalysis analysis,
        MLModelSuite models)
    {
        var summary = $@"
CLAIMS ANALYSIS EXECUTIVE SUMMARY
==================================

PAYMENT PATTERNS:
- Total Claims: {analysis.PaymentPatterns.TotalClaims:N0}
- Payment Rate: {analysis.PaymentPatterns.PaymentRate:F2}%
- Avg Payment: ${analysis.PaymentPatterns.AvgPaymentAmount:N2}
- Payment/Charge Ratio: {analysis.PaymentPatterns.PaymentToChargeRatio:F2}%

OFFICE INSIGHTS:
- Total Offices Analyzed: {analysis.OfficeAnalysis.TotalOffices}
- Top Office by Volume: {analysis.OfficeAnalysis.TopOfficesByVolume.FirstOrDefault()?.OfficeNum ?? "N/A"}
- Top Office by Revenue: {analysis.OfficeAnalysis.TopOfficesByRevenue.FirstOrDefault()?.OfficeNum ?? "N/A"}

ANOMALY DETECTION:
- Anomalies Detected: {analysis.Anomalies.AnomaliesDetected:N0} ({analysis.Anomalies.AnomalyPercentage:F2}%)
- Mean Claim Amount: ${analysis.Anomalies.Mean:N2}
- Std Deviation: ${analysis.Anomalies.StandardDeviation:N2}

ML MODEL PERFORMANCE:
- Payment Model R²: {models.PaymentPredictionModel.RSquared:F4}
- Payment Model MAE: ${models.PaymentPredictionModel.MeanAbsoluteError:N2}
- Denial Risk Model Accuracy: {models.DenialRiskModel.Accuracy:F4}
- Denial Risk Model AUC: {models.DenialRiskModel.AreaUnderRocCurve:F4}

Generated: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC
";
        return summary;
    }
}

// Manager result models
public class ComprehensiveClaimAnalysis
{
    public PaymentPatternAnalysis PaymentPatterns { get; set; } = new();
    public ProcedureAnalysis ProcedureAnalysis { get; set; } = new();
    public AnomalyDetectionResult Anomalies { get; set; } = new();
    public DateTime AnalysisDate { get; set; }
    public DateRange DateRange { get; set; } = new();
}

public class MLModelSuite
{
    public PaymentPredictionModel PaymentPredictionModel { get; set; } = null!;
    public DenialRiskModel DenialRiskModel { get; set; } = null!;
    public DateRange TrainingDataRange { get; set; } = new();
    public DateTime CreatedDate { get; set; }
}

public class ClaimInsightsReport
{
    public ComprehensiveClaimAnalysis Analysis { get; set; } = new();
    public MLModelSuite Models { get; set; } = new();
    public DateTime GeneratedDate { get; set; }
    public string Summary { get; set; } = string.Empty;
}
