using ClaimsMLFramework.Domain;
using ClaimsMLFramework.Infrastructure.Accessors;
using Microsoft.Extensions.Logging;
using System.Net.Http.Json;
using System.Text.Json;

namespace ClaimsMLFramework.Application.Engines;

/// <summary>
/// Engine for building claim projections with ML-powered predictions
/// </summary>
public class ClaimProjectionEngine
{
    private readonly ClaimProjectionAccessor _accessor;
    private readonly ILogger<ClaimProjectionEngine> _logger;
    private readonly HttpClient _httpClient;
    private readonly string _mlServiceUrl;

    public ClaimProjectionEngine(
        ClaimProjectionAccessor accessor,
        ILogger<ClaimProjectionEngine> logger,
        HttpClient? httpClient = null,
        string mlServiceUrl = "http://localhost:5001")
    {
        _accessor = accessor;
        _logger = logger;
        _httpClient = httpClient ?? new HttpClient();
        _mlServiceUrl = mlServiceUrl;
    }

    /// <summary>
    /// Get the accessor for advanced queries
    /// </summary>
    public ClaimProjectionAccessor GetAccessor() => _accessor;

    /// <summary>
    /// Build a complete claim projection with ML predictions
    /// </summary>
    public async Task<Result<ClaimProjection>> ProjectClaimAsync(ClaimProjectionRequest request)
    {
        try
        {
            _logger.LogInformation(
                "Building claim projection for {Carrier}/{Plan} with {Count} line items",
                request.CarrierName, request.PlanName, request.LineItems.Count);

            var projection = new ClaimProjection
            {
                CarrierName = request.CarrierName,
                PlanName = request.PlanName,
                ServiceDate = request.ServiceDate,
                PatientAge = request.PatientAge,
                PatientSex = request.PatientSex
            };

            // Get historical stats for all procedures in bulk
            var procedureCodes = request.LineItems
                .Select(li => li.ProcedureCode!)
                .Where(p => !string.IsNullOrEmpty(p))
                .Distinct()
                .ToList();

            var statsResult = await _accessor.GetBulkHistoricalStatsAsync(
                request.CarrierName!,
                request.PlanName!,
                procedureCodes,
                request.ServiceDate.Year
            );

            var historicalStats = statsResult.IsSuccess
                ? statsResult.Data!.ToDictionary(s => s.ProcedureCode!)
                : new Dictionary<string, CarrierProcedureStats>();

            // Get ML predictions
            var mlPredictions = await GetMLPredictionsAsync(request);

            // Build line item projections
            for (int i = 0; i < request.LineItems.Count; i++)
            {
                var lineItemRequest = request.LineItems[i];
                var lineItemProjection = await ProjectLineItemAsync(
                    lineItemRequest,
                    request,
                    historicalStats,
                    mlPredictions?.ElementAtOrDefault(i)
                );
                projection.LineItems.Add(lineItemProjection);
            }

            _logger.LogInformation(
                "Claim projection complete: Total ${Total:N2} (Ins: ${Ins:N2}, Pat: ${Pat:N2}), Confidence: {Conf:P0}",
                projection.TotalPredictedPayment,
                projection.TotalPredictedInsPayment,
                projection.TotalPredictedPatPayment,
                projection.AvgConfidence);

            return Result<ClaimProjection>.Success(projection);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to build claim projection");
            return Result<ClaimProjection>.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Project a single line item with ML and historical data
    /// </summary>
    private async Task<LineItemProjection> ProjectLineItemAsync(
        LineItemRequest lineItem,
        ClaimProjectionRequest claimRequest,
        Dictionary<string, CarrierProcedureStats> historicalStats,
        MLPredictionResponse? mlPrediction)
    {
        var projection = new LineItemProjection
        {
            ProcedureCode = lineItem.ProcedureCode,
            ModifierCode = lineItem.ModifierCode,
            ChargeAmount = lineItem.ChargeAmount,
            Quantity = lineItem.Quantity,
            PlaceOfService = lineItem.PlaceOfService
        };

        // Get historical stats
        if (historicalStats.TryGetValue(lineItem.ProcedureCode!, out var stats))
        {
            projection.HistoricalAvgInsPayment = stats.AvgInsPayment;
            projection.HistoricalAvgPatPayment = stats.AvgPatPayment;
            projection.HistoricalPaymentRate = stats.AvgTotalPayment > 0 && lineItem.ChargeAmount > 0
                ? (stats.AvgTotalPayment / lineItem.ChargeAmount) * 100
                : 0;
            projection.HistoricalStdDev = stats.StdDevInsPayment;
            projection.HistoricalSampleSize = stats.LineItemCount;
        }

        // Apply ML predictions
        if (mlPrediction != null)
        {
            projection.PredictedInsPayment = mlPrediction.PredictedInsPayment;
            projection.PredictedPatPayment = mlPrediction.PredictedPatPayment;
            projection.Confidence = mlPrediction.Confidence;
        }
        else
        {
            // Fallback to historical averages
            projection.PredictedInsPayment = projection.HistoricalAvgInsPayment;
            projection.PredictedPatPayment = projection.HistoricalAvgPatPayment;
            projection.Confidence = projection.HistoricalSampleSize > 10 ? 0.6m : 0.4m;
        }

        // Calculate derived values
        projection.PredictedAllowance = projection.PredictedInsPayment + projection.PredictedPatPayment;
        projection.PredictedAdjustment = lineItem.ChargeAmount - projection.PredictedAllowance;
        projection.PredictedCopay = projection.PredictedPatPayment;

        // Calculate denial risk
        projection.DenialRisk = CalculateDenialRisk(projection);

        // Generate recommendations
        projection.Recommendations = GenerateRecommendations(projection);
        projection.RiskLevel = DetermineRiskLevel(projection);

        return projection;
    }

    /// <summary>
    /// Call ML service for predictions
    /// </summary>
    private async Task<List<MLPredictionResponse>?> GetMLPredictionsAsync(ClaimProjectionRequest request)
    {
        try
        {
            var mlRequests = request.LineItems.Select(li => new
            {
                CarrierName = request.CarrierName,
                PlanName = request.PlanName,
                ProcedureCode = li.ProcedureCode,
                ServiceYear = request.ServiceDate.Year,
                PatientAge = request.PatientAge ?? 40,
                PatientSex = request.PatientSex ?? "U",
                ServiceDayOfWeek = (int)request.ServiceDate.DayOfWeek + 1,
                ServiceMonth = request.ServiceDate.Month,
                ChargeAmount = li.ChargeAmount,
                HasAdjustment = 0,
                ModifierCode = li.ModifierCode,
                PlaceOfService = li.PlaceOfService
            }).ToList();

            var response = await _httpClient.PostAsJsonAsync($"{_mlServiceUrl}/api/predict", mlRequests);

            if (response.IsSuccessStatusCode)
            {
                var predictions = await response.Content.ReadFromJsonAsync<List<MLPredictionResponse>>();
                _logger.LogInformation("ML predictions retrieved successfully: {Count} items", predictions?.Count ?? 0);
                return predictions;
            }
            else
            {
                _logger.LogWarning("ML service returned {StatusCode}, falling back to historical averages", response.StatusCode);
                return null;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get ML predictions, falling back to historical averages");
            return null;
        }
    }

    /// <summary>
    /// Calculate denial risk based on multiple factors
    /// </summary>
    private decimal CalculateDenialRisk(LineItemProjection projection)
    {
        decimal risk = 0;

        // Low confidence increases risk
        if (projection.Confidence < 0.7m) risk += 0.15m;
        if (projection.Confidence < 0.5m) risk += 0.15m;

        // High variance from historical increases risk
        if (projection.IsHighVariance) risk += 0.2m;

        // Low historical sample size increases risk
        if (projection.HistoricalSampleSize < 10) risk += 0.15m;

        // Large adjustments increase risk
        if (projection.PredictedAdjustment > projection.ChargeAmount * 0.5m) risk += 0.2m;

        // Zero payment is high risk
        if (projection.PredictedInsPayment <= 0 && projection.PredictedPatPayment <= 0) risk += 0.4m;

        return Math.Min(risk, 1.0m);
    }

    /// <summary>
    /// Generate actionable recommendations
    /// </summary>
    private List<string> GenerateRecommendations(LineItemProjection projection)
    {
        var recommendations = new List<string>();

        if (projection.DenialRisk > 0.5m)
        {
            recommendations.Add("HIGH RISK: Pre-authorization recommended before submission");
        }

        if (projection.IsHighVariance)
        {
            recommendations.Add($"Variance alert: {projection.VariancePct:+0.0;-0.0}% from historical average");
        }

        if (projection.Confidence < 0.6m)
        {
            recommendations.Add("Low confidence prediction - verify benefits before submission");
        }

        if (projection.HistoricalSampleSize < 10)
        {
            recommendations.Add($"Limited historical data (n={projection.HistoricalSampleSize}) - verify coverage");
        }

        if (projection.PredictedAdjustment > projection.ChargeAmount * 0.5m)
        {
            recommendations.Add($"Large expected adjustment (${projection.PredictedAdjustment:N2}) - review pricing");
        }

        if (string.IsNullOrEmpty(projection.ModifierCode) && projection.PredictedInsPayment < projection.HistoricalAvgInsPayment * 0.8m)
        {
            recommendations.Add("Consider adding modifier to improve reimbursement");
        }

        if (projection.PredictedPatPayment > projection.PredictedInsPayment * 2)
        {
            recommendations.Add("High patient responsibility - consider payment plan");
        }

        return recommendations;
    }

    /// <summary>
    /// Determine overall risk level
    /// </summary>
    private string DetermineRiskLevel(LineItemProjection projection)
    {
        if (projection.DenialRisk > 0.7m) return "CRITICAL";
        if (projection.DenialRisk > 0.5m) return "HIGH";
        if (projection.DenialRisk > 0.3m) return "MEDIUM";
        return "LOW";
    }
}

/// <summary>
/// Response from ML prediction service
/// </summary>
public class MLPredictionResponse
{
    public decimal PredictedInsPayment { get; set; }
    public decimal PredictedPatPayment { get; set; }
    public decimal Confidence { get; set; }
    public string? Model { get; set; }
}
