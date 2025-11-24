using ClaimsMLFramework.Domain;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using System.Data;

namespace ClaimsMLFramework.Infrastructure.Accessors;

/// <summary>
/// Accessor for historical payment statistics used in claim projections
/// </summary>
public class ClaimProjectionAccessor : BaseAccessor
{
    public ClaimProjectionAccessor(string connectionString, ILogger<ClaimProjectionAccessor> logger)
        : base(connectionString, logger)
    {
    }

    /// <summary>
    /// Get historical payment statistics for a specific carrier/plan/procedure/year combination
    /// </summary>
    public async Task<Result<CarrierProcedureStats?>> GetHistoricalStatsAsync(
        string carrierName, 
        string planName, 
        string procedureCode, 
        int serviceYear)
    {
        try
        {
            const string sql = @"
                SELECT TOP 1
                    COUNT(DISTINCT li.ClaimId) AS ClaimCount,
                    COUNT(li.LineItemId) AS LineItemCount,
                    AVG(CASE WHEN bt.TransTypeId = 1 THEN bt.Amount ELSE 0 END) AS AvgInsPayment,
                    AVG(CASE WHEN bt.TransTypeId = 2 THEN bt.Amount ELSE 0 END) AS AvgPatPayment,
                    AVG(CASE WHEN bt.TransTypeId = 1 OR bt.TransTypeId = 2 THEN bt.Amount ELSE 0 END) AS AvgTotalPayment,
                    STDEV(CASE WHEN bt.TransTypeId = 1 THEN bt.Amount ELSE 0 END) AS StdDevInsPayment,
                    AVG(CASE WHEN bt.TransTypeId NOT IN (1,2) THEN ABS(bt.Amount) ELSE 0 END) AS AvgAdjustment,
                    COUNT(CASE WHEN bt.TransTypeId NOT IN (1,2) THEN 1 END) * 1.0 / COUNT(li.LineItemId) AS AdjustmentRate,
                    AVG(CASE WHEN ar.InsAR + ar.PatAR > 0 THEN 1.0 ELSE 0.0 END) AS OutstandingRate
                FROM BillingClaimLineItem li WITH (NOLOCK)
                INNER JOIN BillingClaim bc WITH (NOLOCK) ON bc.ClaimId = li.ClaimId
                INNER JOIN BillingClaimData bcd WITH (NOLOCK) ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
                INNER JOIN BillingLineDetails bld WITH (NOLOCK) ON bld.LineItemId = li.LineItemId AND bld.IsCurrent = 1
                LEFT JOIN BillingTransaction bt WITH (NOLOCK) ON bt.LineItemId = li.LineItemId
                LEFT JOIN BillingLineItemCurrentAR ar WITH (NOLOCK) ON ar.LineItemId = li.LineItemId
                WHERE bcd.CarrierName = @CarrierName
                  AND bcd.PlanName = @PlanName
                  AND bld.ProcedureCode = @ProcedureCode
                  AND YEAR(bc.ServiceDate) = @ServiceYear
                  AND bc.ServiceDate >= DATEADD(YEAR, -2, GETDATE())
                GROUP BY bcd.CarrierName, bcd.PlanName, bld.ProcedureCode";

            using var connection = new SqlConnection(_connectionString);
            var result = await connection.QueryFirstOrDefaultAsync<CarrierProcedureStats>(
                sql,
                new { CarrierName = carrierName, PlanName = planName, ProcedureCode = procedureCode, ServiceYear = serviceYear },
                commandTimeout: 60
            );

            _logger.LogInformation(
                "Retrieved historical stats for {Carrier}/{Plan}/{Procedure}/{Year}: {Found}",
                carrierName, planName, procedureCode, serviceYear, result != null);

            return Result<CarrierProcedureStats?>.Success(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get historical stats for {Carrier}/{Plan}/{Procedure}/{Year}",
                carrierName, planName, procedureCode, serviceYear);
            return Result<CarrierProcedureStats?>.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Find matching historical claims for comparison
    /// </summary>
    public async Task<Result<List<HistoricalClaim>>> FindMatchingClaimsAsync(
        string carrierName,
        string planName,
        List<string> procedureCodes,
        DateTime serviceDate,
        int maxResults = 10)
    {
        try
        {
            const string sql = @"
                SELECT TOP (@MaxResults)
                    bc.ClaimId,
                    bc.ServiceDate,
                    bc.CompanyID AS CompanyId,
                    bcd.CarrierName,
                    bcd.PlanName,
                    bcd.PatientSex,
                    DATEDIFF(YEAR, bcd.PatientDob, bc.ServiceDate) AS PatientAge,
                    COUNT(DISTINCT li.LineItemId) AS LineItemCount,
                    SUM(CASE WHEN bt.TransTypeId = 1 THEN bt.Amount ELSE 0 END) AS TotalInsPayment,
                    SUM(CASE WHEN bt.TransTypeId = 2 THEN bt.Amount ELSE 0 END) AS TotalPatPayment,
                    SUM(CASE WHEN bt.TransTypeId NOT IN (1,2) THEN ABS(bt.Amount) ELSE 0 END) AS TotalAdjustments,
                    SUM(ISNULL(ar.InsAR, 0) + ISNULL(ar.PatAR, 0)) AS TotalAR
                FROM BillingClaim bc WITH (NOLOCK)
                INNER JOIN BillingClaimData bcd WITH (NOLOCK) ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
                INNER JOIN BillingClaimLineItem li WITH (NOLOCK) ON li.ClaimId = bc.ClaimId
                INNER JOIN BillingLineDetails bld WITH (NOLOCK) ON bld.LineItemId = li.LineItemId AND bld.IsCurrent = 1
                LEFT JOIN BillingTransaction bt WITH (NOLOCK) ON bt.LineItemId = li.LineItemId
                LEFT JOIN BillingLineItemCurrentAR ar WITH (NOLOCK) ON ar.LineItemId = li.LineItemId
                WHERE bcd.CarrierName = @CarrierName
                  AND bcd.PlanName = @PlanName
                  AND bld.ProcedureCode IN @ProcedureCodes
                  AND bc.ServiceDate >= DATEADD(YEAR, -2, @ServiceDate)
                  AND bc.ServiceDate < @ServiceDate
                GROUP BY bc.ClaimId, bc.ServiceDate, bc.CompanyID, bcd.CarrierName, bcd.PlanName, 
                         bcd.PatientSex, bcd.PatientDob
                HAVING COUNT(DISTINCT bld.ProcedureCode) = @ProcedureCount
                ORDER BY ABS(DATEDIFF(DAY, bc.ServiceDate, @ServiceDate)) ASC";

            using var connection = new SqlConnection(_connectionString);
            var results = await connection.QueryAsync<HistoricalClaim>(
                sql,
                new
                {
                    CarrierName = carrierName,
                    PlanName = planName,
                    ProcedureCodes = procedureCodes,
                    ServiceDate = serviceDate,
                    ProcedureCount = procedureCodes.Count,
                    MaxResults = maxResults
                },
                commandTimeout: 60
            );

            var claims = results.ToList();
            _logger.LogInformation(
                "Found {Count} matching claims for {Carrier}/{Plan} with {ProcCount} procedures",
                claims.Count, carrierName, planName, procedureCodes.Count);

            return Result<List<HistoricalClaim>>.Success(claims);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to find matching claims");
            return Result<List<HistoricalClaim>>.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Get line item details for a specific claim
    /// </summary>
    public async Task<Result<List<HistoricalLineItem>>> GetClaimLineItemsAsync(int claimId)
    {
        try
        {
            const string sql = @"
                SELECT
                    li.LineItemId,
                    li.ClaimId,
                    bld.ProcedureCode,
                    bld.ModifierCode1 AS ModifierCode,
                    0 AS ChargeAmount,
                    1 AS Quantity,
                    SUM(CASE WHEN bt.TransTypeId = 1 THEN bt.Amount ELSE 0 END) AS ActualInsPayment,
                    SUM(CASE WHEN bt.TransTypeId = 2 THEN bt.Amount ELSE 0 END) AS ActualPatPayment,
                    SUM(CASE WHEN bt.TransTypeId NOT IN (1,2) THEN ABS(bt.Amount) ELSE 0 END) AS ActualAdjustment,
                    ISNULL(ar.InsAR, 0) + ISNULL(ar.PatAR, 0) AS ActualAR
                FROM BillingClaimLineItem li WITH (NOLOCK)
                INNER JOIN BillingLineDetails bld WITH (NOLOCK) ON bld.LineItemId = li.LineItemId AND bld.IsCurrent = 1
                LEFT JOIN BillingTransaction bt WITH (NOLOCK) ON bt.LineItemId = li.LineItemId
                LEFT JOIN BillingLineItemCurrentAR ar WITH (NOLOCK) ON ar.LineItemId = li.LineItemId
                WHERE li.ClaimId = @ClaimId
                GROUP BY li.LineItemId, li.ClaimId, bld.ProcedureCode, bld.ModifierCode1, ar.InsAR, ar.PatAR";

            using var connection = new SqlConnection(_connectionString);
            var results = await connection.QueryAsync<HistoricalLineItem>(sql, new { ClaimId = claimId }, commandTimeout: 30);

            var lineItems = results.ToList();
            _logger.LogInformation("Retrieved {Count} line items for claim {ClaimId}", lineItems.Count, claimId);

            return Result<List<HistoricalLineItem>>.Success(lineItems);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get line items for claim {ClaimId}", claimId);
            return Result<List<HistoricalLineItem>>.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Get bulk historical statistics for multiple procedures
    /// </summary>
    public async Task<Result<List<CarrierProcedureStats>>> GetBulkHistoricalStatsAsync(
        string carrierName,
        string planName,
        List<string> procedureCodes,
        int serviceYear)
    {
        try
        {
            const string sql = @"
                SELECT
                    bld.ProcedureCode,
                    COUNT(DISTINCT li.ClaimId) AS ClaimCount,
                    COUNT(li.LineItemId) AS LineItemCount,
                    AVG(CASE WHEN bt.TransTypeId = 1 THEN bt.Amount ELSE 0 END) AS AvgInsPayment,
                    AVG(CASE WHEN bt.TransTypeId = 2 THEN bt.Amount ELSE 0 END) AS AvgPatPayment,
                    AVG(CASE WHEN bt.TransTypeId = 1 OR bt.TransTypeId = 2 THEN bt.Amount ELSE 0 END) AS AvgTotalPayment,
                    STDEV(CASE WHEN bt.TransTypeId = 1 THEN bt.Amount ELSE 0 END) AS StdDevInsPayment,
                    AVG(CASE WHEN bt.TransTypeId NOT IN (1,2) THEN ABS(bt.Amount) ELSE 0 END) AS AvgAdjustment,
                    COUNT(CASE WHEN bt.TransTypeId NOT IN (1,2) THEN 1 END) * 1.0 / COUNT(li.LineItemId) AS AdjustmentRate,
                    AVG(CASE WHEN ar.InsAR + ar.PatAR > 0 THEN 1.0 ELSE 0.0 END) AS OutstandingRate
                FROM BillingClaimLineItem li WITH (NOLOCK)
                INNER JOIN BillingClaim bc WITH (NOLOCK) ON bc.ClaimId = li.ClaimId
                INNER JOIN BillingClaimData bcd WITH (NOLOCK) ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
                INNER JOIN BillingLineDetails bld WITH (NOLOCK) ON bld.LineItemId = li.LineItemId AND bld.IsCurrent = 1
                LEFT JOIN BillingTransaction bt WITH (NOLOCK) ON bt.LineItemId = li.LineItemId
                LEFT JOIN BillingLineItemCurrentAR ar WITH (NOLOCK) ON ar.LineItemId = li.LineItemId
                WHERE bcd.CarrierName = @CarrierName
                  AND bcd.PlanName = @PlanName
                  AND bld.ProcedureCode IN @ProcedureCodes
                  AND YEAR(bc.ServiceDate) = @ServiceYear
                  AND bc.ServiceDate >= DATEADD(YEAR, -2, GETDATE())
                GROUP BY bld.ProcedureCode";

            using var connection = new SqlConnection(_connectionString);
            var results = await connection.QueryAsync<CarrierProcedureStats>(
                sql,
                new { CarrierName = carrierName, PlanName = planName, ProcedureCodes = procedureCodes, ServiceYear = serviceYear },
                commandTimeout: 90
            );

            var statsList = results.ToList();
            _logger.LogInformation(
                "Retrieved bulk historical stats for {Carrier}/{Plan}/{Year}: {Count} procedures",
                carrierName, planName, serviceYear, statsList.Count);

            return Result<List<CarrierProcedureStats>>.Success(statsList);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get bulk historical stats");
            return Result<List<CarrierProcedureStats>>.Failure(ex.Message);
        }
    }
}

/// <summary>
/// Historical statistics for a carrier/plan/procedure combination
/// </summary>
public class CarrierProcedureStats
{
    public string? ProcedureCode { get; set; }
    public int ClaimCount { get; set; }
    public int LineItemCount { get; set; }
    public decimal AvgInsPayment { get; set; }
    public decimal AvgPatPayment { get; set; }
    public decimal AvgTotalPayment { get; set; }
    public decimal StdDevInsPayment { get; set; }
    public decimal AvgAdjustment { get; set; }
    public decimal AdjustmentRate { get; set; }
    public decimal OutstandingRate { get; set; }
}

/// <summary>
/// Historical claim for comparison
/// </summary>
public class HistoricalClaim
{
    public int ClaimId { get; set; }
    public DateTime ServiceDate { get; set; }
    public string? CompanyId { get; set; }
    public string? CarrierName { get; set; }
    public string? PlanName { get; set; }
    public string? PatientSex { get; set; }
    public int? PatientAge { get; set; }
    public int LineItemCount { get; set; }
    public decimal TotalInsPayment { get; set; }
    public decimal TotalPatPayment { get; set; }
    public decimal TotalAdjustments { get; set; }
    public decimal TotalAR { get; set; }
    public decimal TotalPayment => TotalInsPayment + TotalPatPayment;
}

/// <summary>
/// Historical line item for comparison
/// </summary>
public class HistoricalLineItem
{
    public int LineItemId { get; set; }
    public int ClaimId { get; set; }
    public string? ProcedureCode { get; set; }
    public string? ModifierCode { get; set; }
    public decimal ChargeAmount { get; set; }
    public int Quantity { get; set; }
    public decimal ActualInsPayment { get; set; }
    public decimal ActualPatPayment { get; set; }
    public decimal ActualAdjustment { get; set; }
    public decimal ActualAR { get; set; }
    public decimal ActualTotalPayment => ActualInsPayment + ActualPatPayment;
}
