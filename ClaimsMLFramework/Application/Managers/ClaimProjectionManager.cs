using ClaimsMLFramework.Application.Engines;
using ClaimsMLFramework.Domain;
using ClaimsMLFramework.Infrastructure.Accessors;
using Microsoft.Extensions.Logging;

namespace ClaimsMLFramework.Application.Managers;

/// <summary>
/// Manager for orchestrating claim projection workflows
/// </summary>
public class ClaimProjectionManager
{
    private readonly ClaimProjectionEngine _engine;
    private readonly ILogger<ClaimProjectionManager> _logger;

    public ClaimProjectionManager(
        ClaimProjectionEngine engine,
        ILogger<ClaimProjectionManager> logger)
    {
        _engine = engine;
        _logger = logger;
    }

    /// <summary>
    /// Build and analyze a claim projection
    /// </summary>
    public async Task<Result<ClaimProjectionAnalysis>> BuildAndAnalyzeClaimAsync(ClaimProjectionRequest request)
    {
        try
        {
            _logger.LogInformation("Starting claim projection and analysis");

            // Build projection
            var projectionResult = await _engine.ProjectClaimAsync(request);
            if (!projectionResult.IsSuccess)
            {
                return Result<ClaimProjectionAnalysis>.Failure(projectionResult.ErrorMessage!);
            }

            var projection = projectionResult.Data!;

            // Analyze projection
            var analysis = new ClaimProjectionAnalysis
            {
                Projection = projection,
                TotalCharges = projection.TotalCharges,
                ExpectedInsPayment = projection.TotalPredictedInsPayment,
                ExpectedPatPayment = projection.TotalPredictedPatPayment,
                ExpectedAdjustments = projection.TotalPredictedAdjustment,
                ExpectedAR = projection.TotalExpectedAR,
                PaymentRate = projection.ExpectedPaymentRate,
                AvgConfidence = projection.AvgConfidence,
                HighRiskLineItems = projection.LineItems.Where(li => li.DenialRisk > 0.5m).ToList(),
                MediumRiskLineItems = projection.LineItems.Where(li => li.DenialRisk > 0.3m && li.DenialRisk <= 0.5m).ToList(),
                LowRiskLineItems = projection.LineItems.Where(li => li.DenialRisk <= 0.3m).ToList()
            };

            // Generate summary insights
            analysis.Insights = GenerateInsights(projection);
            analysis.ActionItems = GenerateActionItems(projection);

            _logger.LogInformation(
                "Claim analysis complete: {Insights} insights, {Actions} action items, Risk Profile: {HighRisk}H/{MediumRisk}M/{LowRisk}L",
                analysis.Insights.Count, analysis.ActionItems.Count,
                analysis.HighRiskLineItems.Count, analysis.MediumRiskLineItems.Count, analysis.LowRiskLineItems.Count);

            return Result<ClaimProjectionAnalysis>.Success(analysis);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to build and analyze claim");
            return Result<ClaimProjectionAnalysis>.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Build projection and compare with matching historical claim
    /// </summary>
    public async Task<Result<ProjectionComparison>> ProjectAndCompareAsync(ClaimProjectionRequest request)
    {
        try
        {
            _logger.LogInformation("Building projection and finding matching historical claim");

            // Build projection
            var projectionResult = await BuildAndAnalyzeClaimAsync(request);
            if (!projectionResult.IsSuccess)
            {
                return Result<ProjectionComparison>.Failure(projectionResult.ErrorMessage!);
            }

            var analysis = projectionResult.Data!;

            // Find matching historical claims
            var procedureCodes = request.LineItems.Select(li => li.ProcedureCode!).ToList();
            var matchingClaimsResult = await _engine.GetAccessor().FindMatchingClaimsAsync(
                request.CarrierName!,
                request.PlanName!,
                procedureCodes,
                request.ServiceDate,
                maxResults: 5
            );

            if (!matchingClaimsResult.IsSuccess || !matchingClaimsResult.Data!.Any())
            {
                _logger.LogWarning("No matching historical claims found");
                return Result<ProjectionComparison>.Success(new ProjectionComparison
                {
                    ProjectionAnalysis = analysis,
                    MatchingClaim = null,
                    ComparisonMetrics = null
                });
            }

            // Use the closest matching claim
            var matchingClaim = matchingClaimsResult.Data.First();

            // Get line items for the matching claim
            var lineItemsResult = await _engine.GetAccessor().GetClaimLineItemsAsync(matchingClaim.ClaimId);
            if (!lineItemsResult.IsSuccess)
            {
                _logger.LogWarning("Failed to get line items for matching claim");
                return Result<ProjectionComparison>.Success(new ProjectionComparison
                {
                    ProjectionAnalysis = analysis,
                    MatchingClaim = matchingClaim,
                    ComparisonMetrics = null
                });
            }

            // Calculate comparison metrics
            var metrics = CalculateComparisonMetrics(analysis, matchingClaim, lineItemsResult.Data!);

            var comparison = new ProjectionComparison
            {
                ProjectionAnalysis = analysis,
                MatchingClaim = matchingClaim,
                MatchingLineItems = lineItemsResult.Data,
                ComparisonMetrics = metrics
            };

            _logger.LogInformation(
                "Comparison complete: Predicted ${Predicted:N2} vs Actual ${Actual:N2}, Accuracy: {Accuracy:P1}",
                analysis.ExpectedInsPayment + analysis.ExpectedPatPayment,
                matchingClaim.TotalPayment,
                metrics?.OverallAccuracy ?? 0);

            return Result<ProjectionComparison>.Success(comparison);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to project and compare");
            return Result<ProjectionComparison>.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Calculate comparison metrics between projection and actual
    /// </summary>
    private ComparisonMetrics CalculateComparisonMetrics(
        ClaimProjectionAnalysis analysis,
        Infrastructure.Accessors.HistoricalClaim actualClaim,
        List<Infrastructure.Accessors.HistoricalLineItem> actualLineItems)
    {
        var predicted = analysis.ExpectedInsPayment + analysis.ExpectedPatPayment;
        var actual = actualClaim.TotalPayment;

        var metrics = new ComparisonMetrics
        {
            PredictedTotal = predicted,
            ActualTotal = actual,
            Variance = predicted - actual,
            VariancePct = actual > 0 ? ((predicted - actual) / actual) * 100 : 0,
            AbsoluteError = Math.Abs(predicted - actual),
            PercentageError = actual > 0 ? Math.Abs((predicted - actual) / actual) * 100 : 0,
            OverallAccuracy = actual > 0 ? Math.Max(0, 1 - Math.Abs((predicted - actual) / actual)) : 0
        };

        // Insurance payment accuracy
        metrics.InsPaymentVariance = analysis.ExpectedInsPayment - actualClaim.TotalInsPayment;
        metrics.InsPaymentAccuracy = actualClaim.TotalInsPayment > 0
            ? Math.Max(0, 1 - Math.Abs((analysis.ExpectedInsPayment - actualClaim.TotalInsPayment) / actualClaim.TotalInsPayment))
            : 0;

        // Patient payment accuracy
        metrics.PatPaymentVariance = analysis.ExpectedPatPayment - actualClaim.TotalPatPayment;
        metrics.PatPaymentAccuracy = actualClaim.TotalPatPayment > 0
            ? Math.Max(0, 1 - Math.Abs((analysis.ExpectedPatPayment - actualClaim.TotalPatPayment) / actualClaim.TotalPatPayment))
            : 0;

        // Line item comparisons
        metrics.LineItemComparisons = new List<LineItemComparison>();
        foreach (var actualItem in actualLineItems)
        {
            var projectedItem = analysis.Projection?.LineItems
                .FirstOrDefault(p => p.ProcedureCode == actualItem.ProcedureCode);

            if (projectedItem != null)
            {
                var predictedItemTotal = projectedItem.PredictedInsPayment + projectedItem.PredictedPatPayment;
                var actualItemTotal = actualItem.ActualTotalPayment;

                metrics.LineItemComparisons.Add(new LineItemComparison
                {
                    ProcedureCode = actualItem.ProcedureCode,
                    PredictedInsPayment = projectedItem.PredictedInsPayment,
                    ActualInsPayment = actualItem.ActualInsPayment,
                    PredictedPatPayment = projectedItem.PredictedPatPayment,
                    ActualPatPayment = actualItem.ActualPatPayment,
                    Variance = predictedItemTotal - actualItemTotal,
                    VariancePct = actualItemTotal > 0 ? ((predictedItemTotal - actualItemTotal) / actualItemTotal) * 100 : 0,
                    Accuracy = actualItemTotal > 0 ? Math.Max(0, 1 - Math.Abs((predictedItemTotal - actualItemTotal) / actualItemTotal)) : 0
                });
            }
        }

        return metrics;
    }

    /// <summary>
    /// Compare multiple claim scenarios
    /// </summary>
    public async Task<Result<List<ClaimProjectionAnalysis>>> CompareScenarios(List<ClaimProjectionRequest> scenarios)
    {
        try
        {
            _logger.LogInformation("Comparing {Count} claim scenarios", scenarios.Count);

            var analyses = new List<ClaimProjectionAnalysis>();

            foreach (var scenario in scenarios)
            {
                var result = await BuildAndAnalyzeClaimAsync(scenario);
                if (result.IsSuccess)
                {
                    analyses.Add(result.Data!);
                }
            }

            _logger.LogInformation("Scenario comparison complete: {Count} analyzed", analyses.Count);

            return Result<List<ClaimProjectionAnalysis>>.Success(analyses);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to compare scenarios");
            return Result<List<ClaimProjectionAnalysis>>.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Generate business insights from projection
    /// </summary>
    private List<string> GenerateInsights(ClaimProjection projection)
    {
        var insights = new List<string>();

        // Payment rate insight
        if (projection.ExpectedPaymentRate < 50)
        {
            insights.Add($"⚠️  Low expected payment rate ({projection.ExpectedPaymentRate:F1}%) - consider alternative billing");
        }
        else if (projection.ExpectedPaymentRate > 90)
        {
            insights.Add($"✓ Excellent expected payment rate ({projection.ExpectedPaymentRate:F1}%)");
        }

        // Confidence insight
        if (projection.AvgConfidence < 0.6m)
        {
            insights.Add($"⚠️  Low confidence predictions (avg {projection.AvgConfidence:P0}) - verify benefits");
        }
        else if (projection.AvgConfidence > 0.85m)
        {
            insights.Add($"✓ High confidence predictions (avg {projection.AvgConfidence:P0})");
        }

        // Patient responsibility insight
        var patientPct = projection.TotalCharges > 0
            ? (projection.TotalPredictedPatPayment / projection.TotalCharges) * 100
            : 0;

        if (patientPct > 40)
        {
            insights.Add($"💰 High patient responsibility ({patientPct:F1}%) - discuss payment options");
        }

        // Risk insight
        if (projection.HasHighRiskItems)
        {
            insights.Add($"🚨 Contains high-risk procedures - pre-authorization recommended");
        }

        // Expected AR insight
        if (projection.TotalExpectedAR > projection.TotalCharges * 0.3m)
        {
            insights.Add($"📊 Significant expected AR (${projection.TotalExpectedAR:N2}) - follow-up required");
        }

        return insights;
    }

    /// <summary>
    /// Generate actionable items
    /// </summary>
    private List<string> GenerateActionItems(ClaimProjection projection)
    {
        var actions = new List<string>();

        // High risk items
        var highRiskCount = projection.LineItems.Count(li => li.DenialRisk > 0.5m);
        if (highRiskCount > 0)
        {
            actions.Add($"Obtain pre-authorization for {highRiskCount} high-risk procedure(s)");
        }

        // Low confidence items
        var lowConfCount = projection.LineItems.Count(li => li.Confidence < 0.6m);
        if (lowConfCount > 0)
        {
            actions.Add($"Verify benefits for {lowConfCount} procedure(s) with low confidence");
        }

        // Missing modifiers
        var noModifierCount = projection.LineItems.Count(li =>
            string.IsNullOrEmpty(li.ModifierCode) &&
            li.PredictedInsPayment < li.HistoricalAvgInsPayment * 0.8m);
        if (noModifierCount > 0)
        {
            actions.Add($"Review {noModifierCount} procedure(s) for missing modifiers");
        }

        // High patient responsibility
        var highPatientItems = projection.LineItems
            .Where(li => li.PredictedPatPayment > li.ChargeAmount * 0.5m)
            .ToList();
        if (highPatientItems.Any())
        {
            actions.Add($"Discuss payment plan for {highPatientItems.Count} high-cost procedure(s)");
        }

        // High variance items
        var highVarianceCount = projection.LineItems.Count(li => li.IsHighVariance);
        if (highVarianceCount > 0)
        {
            actions.Add($"Investigate {highVarianceCount} procedure(s) with unusual payment patterns");
        }

        return actions;
    }
}

/// <summary>
/// Complete claim projection analysis with insights
/// </summary>
public class ClaimProjectionAnalysis
{
    public ClaimProjection? Projection { get; set; }

    // Financial Summary
    public decimal TotalCharges { get; set; }
    public decimal ExpectedInsPayment { get; set; }
    public decimal ExpectedPatPayment { get; set; }
    public decimal ExpectedAdjustments { get; set; }
    public decimal ExpectedAR { get; set; }
    public decimal PaymentRate { get; set; }

    // Confidence & Risk
    public decimal AvgConfidence { get; set; }
    public List<LineItemProjection> HighRiskLineItems { get; set; } = new();
    public List<LineItemProjection> MediumRiskLineItems { get; set; } = new();
    public List<LineItemProjection> LowRiskLineItems { get; set; } = new();

    // Insights & Actions
    public List<string> Insights { get; set; } = new();
    public List<string> ActionItems { get; set; } = new();

    // Summary metrics
    public string RiskProfile => $"{HighRiskLineItems.Count}H / {MediumRiskLineItems.Count}M / {LowRiskLineItems.Count}L";
    public string OverallRisk => HighRiskLineItems.Any() ? "HIGH" : MediumRiskLineItems.Any() ? "MEDIUM" : "LOW";
}

/// <summary>
/// Projection compared with actual historical claim
/// </summary>
public class ProjectionComparison
{
    public ClaimProjectionAnalysis? ProjectionAnalysis { get; set; }
    public Infrastructure.Accessors.HistoricalClaim? MatchingClaim { get; set; }
    public List<Infrastructure.Accessors.HistoricalLineItem>? MatchingLineItems { get; set; }
    public ComparisonMetrics? ComparisonMetrics { get; set; }
}

/// <summary>
/// Metrics comparing predicted vs actual
/// </summary>
public class ComparisonMetrics
{
    // Overall metrics
    public decimal PredictedTotal { get; set; }
    public decimal ActualTotal { get; set; }
    public decimal Variance { get; set; }
    public decimal VariancePct { get; set; }
    public decimal AbsoluteError { get; set; }
    public decimal PercentageError { get; set; }
    public decimal OverallAccuracy { get; set; }

    // Insurance payment metrics
    public decimal InsPaymentVariance { get; set; }
    public decimal InsPaymentAccuracy { get; set; }

    // Patient payment metrics
    public decimal PatPaymentVariance { get; set; }
    public decimal PatPaymentAccuracy { get; set; }

    // Line item comparisons
    public List<LineItemComparison> LineItemComparisons { get; set; } = new();

    // Quality assessment
    public string AccuracyGrade => OverallAccuracy switch
    {
        >= 0.95m => "EXCELLENT",
        >= 0.85m => "GOOD",
        >= 0.75m => "FAIR",
        >= 0.60m => "POOR",
        _ => "VERY POOR"
    };
}

/// <summary>
/// Line item prediction vs actual comparison
/// </summary>
public class LineItemComparison
{
    public string? ProcedureCode { get; set; }
    public decimal PredictedInsPayment { get; set; }
    public decimal ActualInsPayment { get; set; }
    public decimal PredictedPatPayment { get; set; }
    public decimal ActualPatPayment { get; set; }
    public decimal Variance { get; set; }
    public decimal VariancePct { get; set; }
    public decimal Accuracy { get; set; }
}
