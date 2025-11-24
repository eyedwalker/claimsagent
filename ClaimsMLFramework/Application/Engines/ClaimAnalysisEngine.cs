using Microsoft.Extensions.Logging;
using ClaimsMLFramework.Infrastructure.Accessors;
using ClaimsMLFramework.Domain.Results;

namespace ClaimsMLFramework.Application.Engines;

/// <summary>
/// Engine for statistical analysis of claims data
/// Encapsulates business logic for data analysis
/// </summary>
public class ClaimAnalysisEngine
{
    private readonly ClaimInfoAccessor _claimAccessor;
    private readonly ClaimServiceAccessor _serviceAccessor;
    private readonly ILogger<ClaimAnalysisEngine> _logger;

    public ClaimAnalysisEngine(
        ClaimInfoAccessor claimAccessor,
        ClaimServiceAccessor serviceAccessor,
        ILogger<ClaimAnalysisEngine> logger)
    {
        _claimAccessor = claimAccessor;
        _serviceAccessor = serviceAccessor;
        _logger = logger;
    }

    /// <summary>
    /// Analyzes claim payment patterns
    /// </summary>
    public async Task<Result<PaymentPatternAnalysis>> AnalyzePaymentPatternsAsync(
        DateTime? startDate = null,
        DateTime? endDate = null)
    {
        _logger.LogInformation("Analyzing payment patterns from {StartDate} to {EndDate}", 
            startDate, endDate);

        var statsResult = await _claimAccessor.GetStatisticsAsync(startDate, endDate);
        
        if (!statsResult.IsSuccess || statsResult.Data == null)
        {
            return Result<PaymentPatternAnalysis>.Failure(
                statsResult.ErrorMessage ?? "Failed to retrieve statistics");
        }

        var stats = statsResult.Data;
        
        var analysis = new PaymentPatternAnalysis
        {
            TotalClaims = stats.TotalClaims,
            PaidClaims = stats.PaidClaims,
            UnpaidClaims = stats.UnpaidClaims,
            PaymentRate = stats.TotalClaims > 0 
                ? (decimal)stats.PaidClaims / stats.TotalClaims * 100 
                : 0,
            AvgChargeAmount = stats.AvgChargeAmount ?? 0m,
            AvgPaymentAmount = stats.AvgPaymentAmount ?? 0m,
            TotalChargeAmount = stats.TotalChargeAmount ?? 0m,
            TotalPaymentAmount = stats.TotalPaymentAmount ?? 0m,
            PaymentToChargeRatio = stats.TotalChargeAmount > 0 
                ? ((stats.TotalPaymentAmount ?? 0m) / stats.TotalChargeAmount.Value) * 100 
                : 0m,
            DateRange = new DateRange 
            { 
                Start = stats.EarliestClaim ?? DateTime.MinValue,
                End = stats.LatestClaim ?? DateTime.MaxValue
            }
        };

        _logger.LogInformation("Payment analysis complete: {PaymentRate}% payment rate", 
            analysis.PaymentRate);

        return Result<PaymentPatternAnalysis>.Success(analysis);
    }

    /// <summary>
    /// Analyzes top offices by volume and revenue
    /// </summary>
    public async Task<Result<OfficeAnalysis>> AnalyzeOfficesAsync(int topN = 50)
    {
        _logger.LogInformation("Analyzing top {TopN} offices", topN);

        var statsResult = await _serviceAccessor.GetLineItemStatisticsAsync(topN);
        
        if (!statsResult.IsSuccess || statsResult.Data == null)
        {
            return Result<OfficeAnalysis>.Failure(
                statsResult.ErrorMessage ?? "Failed to retrieve office statistics");
        }

        var stats = statsResult.Data.ToList();
        
        var analysis = new OfficeAnalysis
        {
            TotalOffices = stats.Count,
            TopOfficesByVolume = stats
                .OrderByDescending(p => p.TotalLineItems)
                .Take(topN)
                .Select(p => new OfficeInsight
                {
                    OfficeNum = p.OfficeNum,
                    Volume = p.TotalLineItems,
                    AvgChargeAmount = p.AvgChargeAmount ?? 0m,
                    AvgPaymentAmount = p.AvgPaymentAmount ?? 0m,
                    TotalRevenue = p.TotalPaymentAmount ?? 0m,
                    ReimbursementRate = p.AvgChargeAmount > 0 
                        ? ((p.AvgPaymentAmount ?? 0m) / p.AvgChargeAmount.Value) * 100 
                        : 0m
                })
                .ToList(),
            TopOfficesByRevenue = stats
                .OrderByDescending(p => p.TotalPaymentAmount)
                .Take(topN)
                .Select(p => new OfficeInsight
                {
                    OfficeNum = p.OfficeNum,
                    Volume = p.TotalLineItems,
                    AvgChargeAmount = p.AvgChargeAmount ?? 0m,
                    AvgPaymentAmount = p.AvgPaymentAmount ?? 0m,
                    TotalRevenue = p.TotalPaymentAmount ?? 0m,
                    ReimbursementRate = p.AvgChargeAmount > 0 
                        ? ((p.AvgPaymentAmount ?? 0m) / p.AvgChargeAmount.Value) * 100 
                        : 0m
                })
                .ToList()
        };

        _logger.LogInformation("Office analysis complete: {Count} offices analyzed", 
            analysis.TotalOffices);

        return Result<OfficeAnalysis>.Success(analysis);
    }

    /// <summary>
    /// Identifies anomalies in claim amounts
    /// </summary>
    public async Task<Result<AnomalyDetectionResult>> DetectAnomaliesAsync(
        DateTime startDate,
        DateTime endDate)
    {
        _logger.LogInformation("Detecting anomalies from {StartDate} to {EndDate}", 
            startDate, endDate);

        var claimsResult = await _claimAccessor.GetByDateRangeAsync(startDate, endDate, 1, 10000);
        
        if (!claimsResult.IsSuccess || claimsResult.Data == null)
        {
            return Result<AnomalyDetectionResult>.Failure(
                claimsResult.ErrorMessage ?? "Failed to retrieve claims");
        }

        var claims = claimsResult.Data.ToList();
        var chargeAmounts = claims
            .Where(c => c.TotalChargeAmount.HasValue)
            .Select(c => (double)c.TotalChargeAmount!.Value)
            .ToList();

        if (chargeAmounts.Count == 0)
        {
            return Result<AnomalyDetectionResult>.Failure("No charge amounts found");
        }

        // Calculate statistical measures
        var mean = chargeAmounts.Average();
        var variance = chargeAmounts.Select(x => Math.Pow(x - mean, 2)).Average();
        var stdDev = Math.Sqrt(variance);
        
        // Identify outliers using 3-sigma rule
        var lowerBound = mean - (3 * stdDev);
        var upperBound = mean + (3 * stdDev);

        var anomalies = claims
            .Where(c => c.TotalAllowance.HasValue && 
                       ((double)c.TotalAllowance.Value < lowerBound || 
                        (double)c.TotalAllowance.Value > upperBound))
            .Select(c => new ClaimAnomaly
            {
                ClaimId = c.ClaimId,
                ChargeAmount = c.TotalAllowance ?? 0,
                PaymentAmount = c.TotalAllowance ?? 0,
                DeviationFromMean = Math.Abs((double)(c.TotalAllowance ?? 0) - mean),
                AnomalyType = (double)(c.TotalAllowance ?? 0) > upperBound 
                    ? "High Value" 
                    : "Low Value"
            })
            .ToList();

        var result = new AnomalyDetectionResult
        {
            TotalClaimsAnalyzed = claims.Count,
            AnomaliesDetected = anomalies.Count,
            AnomalyPercentage = (decimal)anomalies.Count / claims.Count * 100,
            Mean = (decimal)mean,
            StandardDeviation = (decimal)stdDev,
            LowerBound = (decimal)lowerBound,
            UpperBound = (decimal)upperBound,
            Anomalies = anomalies
        };

        _logger.LogInformation("Anomaly detection complete: {Count} anomalies found ({Percentage}%)", 
            result.AnomaliesDetected, result.AnomalyPercentage);

        return Result<AnomalyDetectionResult>.Success(result);
    }
}

// Analysis result models
public class PaymentPatternAnalysis
{
    public int TotalClaims { get; set; }
    public int PaidClaims { get; set; }
    public int UnpaidClaims { get; set; }
    public decimal PaymentRate { get; set; }
    public decimal AvgChargeAmount { get; set; }
    public decimal AvgPaymentAmount { get; set; }
    public decimal TotalChargeAmount { get; set; }
    public decimal TotalPaymentAmount { get; set; }
    public decimal PaymentToChargeRatio { get; set; }
    public DateRange DateRange { get; set; } = new();
}

public class OfficeAnalysis
{
    public int TotalOffices { get; set; }
    public List<OfficeInsight> TopOfficesByVolume { get; set; } = new();
    public List<OfficeInsight> TopOfficesByRevenue { get; set; } = new();
}

public class OfficeInsight
{
    public string OfficeNum { get; set; } = string.Empty;
    public int Volume { get; set; }
    public decimal AvgChargeAmount { get; set; }
    public decimal AvgPaymentAmount { get; set; }
    public decimal TotalRevenue { get; set; }
    public decimal ReimbursementRate { get; set; }
}

public class AnomalyDetectionResult
{
    public int TotalClaimsAnalyzed { get; set; }
    public int AnomaliesDetected { get; set; }
    public decimal AnomalyPercentage { get; set; }
    public decimal Mean { get; set; }
    public decimal StandardDeviation { get; set; }
    public decimal LowerBound { get; set; }
    public decimal UpperBound { get; set; }
    public List<ClaimAnomaly> Anomalies { get; set; } = new();
}

public class ClaimAnomaly
{
    public int ClaimId { get; set; }
    public decimal ChargeAmount { get; set; }
    public decimal PaymentAmount { get; set; }
    public double DeviationFromMean { get; set; }
    public string AnomalyType { get; set; } = string.Empty;
}

public class DateRange
{
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
}
