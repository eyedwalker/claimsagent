using ClaimsMLDashboard.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace ClaimsMLDashboard.Services;

/// <summary>
/// Service to read carrier and plan statistics from CSV files
/// </summary>
public class CarrierStatsService
{
    private readonly ILogger<CarrierStatsService> _logger;
    private readonly string _csvPath;

    public CarrierStatsService(
        ILogger<CarrierStatsService> logger,
        IConfiguration configuration)
    {
        _logger = logger;
        
        // Default to ClaimsFeatureExtractor output directory
        var basePath = configuration["CarrierStats:CsvPath"] 
            ?? "../ClaimsFeatureExtractor/output/carrier_plan_stats.csv";
        
        _csvPath = Path.GetFullPath(basePath);
    }

    /// <summary>
    /// Load carrier plan statistics from CSV
    /// </summary>
    public async Task<List<CarrierPlanStatistic>> LoadStatisticsAsync(
        string? carrierFilter = null,
        string? procedureFilter = null,
        int? yearFilter = null,
        int maxRecords = 1000)
    {
        var statistics = new List<CarrierPlanStatistic>();

        try
        {
            if (!File.Exists(_csvPath))
            {
                _logger.LogWarning("CSV file not found: {Path}", _csvPath);
                return statistics;
            }

            _logger.LogInformation("Loading carrier stats from: {Path}", _csvPath);

            await foreach (var line in File.ReadLinesAsync(_csvPath))
            {
                // Skip header
                if (line.StartsWith("CarrierName"))
                    continue;

                var stat = ParseCsvLine(line);
                if (stat == null)
                    continue;

                // Apply filters
                if (carrierFilter != null && !stat.CarrierName.Contains(carrierFilter, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (procedureFilter != null && !stat.ProcedureCode.Contains(procedureFilter, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (yearFilter.HasValue && stat.ServiceYear != yearFilter.Value)
                    continue;

                statistics.Add(stat);

                if (statistics.Count >= maxRecords)
                    break;
            }

            _logger.LogInformation("Loaded {Count} statistics", statistics.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load carrier statistics");
        }

        return statistics;
    }

    /// <summary>
    /// Get summary statistics by carrier
    /// </summary>
    public async Task<Dictionary<string, CarrierSummary>> GetCarrierSummariesAsync()
    {
        var allStats = await LoadStatisticsAsync(maxRecords: int.MaxValue);
        
        return allStats
            .GroupBy(s => s.CarrierName)
            .ToDictionary(
                g => g.Key,
                g => new CarrierSummary
                {
                    CarrierName = g.Key,
                    TotalClaims = g.Sum(s => s.ClaimCount),
                    TotalLineItems = g.Sum(s => s.LineItemCount),
                    AvgInsPayment = g.Average(s => s.AvgFinalInsPayment),
                    AvgPatPayment = g.Average(s => s.AvgFinalPatPayment),
                    UniqueProcedureCodes = g.Select(s => s.ProcedureCode).Distinct().Count()
                }
            );
    }

    private CarrierPlanStatistic? ParseCsvLine(string line)
    {
        try
        {
            var parts = line.Split(',');
            if (parts.Length < 20)
                return null;

            return new CarrierPlanStatistic
            {
                CarrierName = parts[0],
                PlanName = parts[1],
                ProcedureCode = parts[2],
                ServiceYear = int.Parse(parts[3]),
                ClaimCount = int.Parse(parts[4]),
                LineItemCount = int.Parse(parts[5]),
                AvgChargeAmount = ParseDecimal(parts[6]),
                AvgRetail = ParseDecimal(parts[7]),
                AvgAllowance = ParseDecimal(parts[8]),
                AvgCopay = ParseDecimal(parts[9]),
                AvgFinalInsPayment = ParseDecimal(parts[10]),
                AvgFinalPatPayment = ParseDecimal(parts[11]),
                AvgTotalPaid = ParseDecimal(parts[12]),
                AvgPaymentRate = ParseDecimal(parts[13]),
                StdDevPaymentRate = ParseDecimal(parts[14]),
                StdDevInsPayment = ParseDecimal(parts[15]),
                AdjustmentRate = ParseDecimal(parts[16]),
                OutstandingRate = ParseDecimal(parts[17]),
                AvgDaysToPayment = ParseDecimal(parts[18]),
                HighVarianceCount = int.Parse(parts[19])
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse CSV line");
            return null;
        }
    }

    private static decimal ParseDecimal(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return 0;

        return decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var result) 
            ? result 
            : 0;
    }
}

public class CarrierSummary
{
    public string CarrierName { get; set; } = string.Empty;
    public int TotalClaims { get; set; }
    public int TotalLineItems { get; set; }
    public decimal AvgInsPayment { get; set; }
    public decimal AvgPatPayment { get; set; }
    public int UniqueProcedureCodes { get; set; }
}
