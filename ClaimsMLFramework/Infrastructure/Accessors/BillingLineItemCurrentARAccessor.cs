using System.Data;
using ClaimsMLFramework.Domain.Models;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace ClaimsMLFramework.Infrastructure.Accessors;

/// <summary>
/// Data accessor for BillingLineItemCurrentAR table
/// Provides fast queries for current AR status without scanning full transaction history
/// </summary>
public class BillingLineItemCurrentARAccessor
{
    private readonly string _connectionString;

    public BillingLineItemCurrentARAccessor(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("Blink") 
            ?? throw new ArgumentNullException(nameof(configuration));
    }

    /// <summary>
    /// Gets current AR for a specific line item
    /// </summary>
    public async Task<BillingLineItemCurrentAR?> GetByLineItemIdAsync(int lineItemId)
    {
        const string sql = @"
            SELECT LineItemId, InsAR, PatAR
            FROM BillingLineItemCurrentAR
            WHERE LineItemId = @LineItemId";

        using var connection = new SqlConnection(_connectionString);
        return await connection.QuerySingleOrDefaultAsync<BillingLineItemCurrentAR>(sql, new { LineItemId = lineItemId });
    }

    /// <summary>
    /// Gets current AR for all line items in a claim
    /// </summary>
    public async Task<IEnumerable<BillingLineItemCurrentAR>> GetByClaimIdAsync(int claimId)
    {
        const string sql = @"
            SELECT ar.LineItemId, ar.InsAR, ar.PatAR
            FROM BillingLineItemCurrentAR ar
            INNER JOIN BillingClaimLineItem li ON li.LineItemId = ar.LineItemId
            WHERE li.ClaimId = @ClaimId";

        using var connection = new SqlConnection(_connectionString);
        return await connection.QueryAsync<BillingLineItemCurrentAR>(sql, new { ClaimId = claimId });
    }

    /// <summary>
    /// Gets aggregated AR summary for a claim
    /// </summary>
    public async Task<ClaimARSummary?> GetClaimARSummaryAsync(int claimId)
    {
        const string sql = @"
            SELECT 
                @ClaimId AS ClaimId,
                COUNT(DISTINCT ar.LineItemId) AS LineItemCount,
                SUM(ABS(ISNULL(ar.InsAR, 0))) AS TotalInsAR,
                SUM(ABS(ISNULL(ar.PatAR, 0))) AS TotalPatAR,
                SUM(ABS(ISNULL(ar.InsAR, 0)) + ABS(ISNULL(ar.PatAR, 0))) AS TotalAR,
                COUNT(CASE WHEN (ABS(ISNULL(ar.InsAR, 0)) + ABS(ISNULL(ar.PatAR, 0))) = 0 THEN 1 END) AS FullyPaidLineItems,
                COUNT(CASE WHEN ar.InsAR <> 0 THEN 1 END) AS LineItemsWithInsBalance,
                COUNT(CASE WHEN ar.PatAR <> 0 THEN 1 END) AS LineItemsWithPatBalance
            FROM BillingClaimLineItem li
            LEFT JOIN BillingLineItemCurrentAR ar ON ar.LineItemId = li.LineItemId
            WHERE li.ClaimId = @ClaimId";

        using var connection = new SqlConnection(_connectionString);
        return await connection.QuerySingleOrDefaultAsync<ClaimARSummary>(sql, new { ClaimId = claimId });
    }

    /// <summary>
    /// Gets AR summary by office for a date range (ML training data)
    /// </summary>
    public async Task<IEnumerable<OfficeARSummary>> GetOfficeARSummaryAsync(
        string officeNum, 
        DateTime startDate, 
        DateTime endDate)
    {
        const string sql = @"
            SELECT 
                bcd.OfficeNum AS OfficeExternalId,
                bc.ServiceDate,
                COUNT(DISTINCT bc.ClaimId) AS ClaimCount,
                COUNT(DISTINCT li.LineItemId) AS LineItemCount,
                SUM(ABS(ISNULL(ar.InsAR, 0))) AS TotalInsAR,
                SUM(ABS(ISNULL(ar.PatAR, 0))) AS TotalPatAR,
                SUM(ABS(ISNULL(ar.InsAR, 0)) + ABS(ISNULL(ar.PatAR, 0))) AS TotalAR,
                AVG(ABS(ISNULL(ar.InsAR, 0)) + ABS(ISNULL(ar.PatAR, 0))) AS AvgARPerLineItem
            FROM BillingClaim bc
            INNER JOIN BillingClaimData bcd ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
            INNER JOIN BillingClaimLineItem li ON li.ClaimId = bc.ClaimId
            LEFT JOIN BillingLineItemCurrentAR ar ON ar.LineItemId = li.LineItemId
            WHERE bcd.OfficeNum = @OfficeNum
                AND bc.ServiceDate BETWEEN @StartDate AND @EndDate
            GROUP BY bcd.OfficeNum, bc.ServiceDate
            ORDER BY bc.ServiceDate";

        using var connection = new SqlConnection(_connectionString);
        return await connection.QueryAsync<OfficeARSummary>(sql, new 
        { 
            OfficeNum = officeNum, 
            StartDate = startDate, 
            EndDate = endDate 
        });
    }

    /// <summary>
    /// Gets AR aging analysis by carrier (ML feature for payment prediction)
    /// </summary>
    public async Task<IEnumerable<CarrierARAnalysis>> GetCarrierARAnalysisAsync(
        string companyId, 
        DateTime asOfDate)
    {
        const string sql = @"
            SELECT 
                bcd.CarrierId AS CarrierExternalId,
                bcd.CarrierName,
                COUNT(DISTINCT bc.ClaimId) AS ClaimCount,
                COUNT(DISTINCT li.LineItemId) AS LineItemCount,
                SUM(ABS(ISNULL(ar.InsAR, 0))) AS TotalInsAR,
                SUM(ABS(ISNULL(ar.PatAR, 0))) AS TotalPatAR,
                AVG(DATEDIFF(DAY, bc.ServiceDate, @AsOfDate)) AS AvgDaysOutstanding,
                COUNT(CASE WHEN DATEDIFF(DAY, bc.ServiceDate, @AsOfDate) > 90 THEN 1 END) AS Over90DaysCount,
                COUNT(CASE WHEN (ABS(ISNULL(ar.InsAR, 0)) + ABS(ISNULL(ar.PatAR, 0))) = 0 THEN 1 END) AS FullyPaidCount
            FROM BillingClaim bc
            INNER JOIN BillingClaimData bcd ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
            INNER JOIN BillingClaimLineItem li ON li.ClaimId = bc.ClaimId
            LEFT JOIN BillingLineItemCurrentAR ar ON ar.LineItemId = li.LineItemId
            WHERE bc.CompanyID = @CompanyId
                AND bc.ServiceDate <= @AsOfDate
            GROUP BY bcd.CarrierId, bcd.CarrierName
            ORDER BY TotalInsAR DESC";

        using var connection = new SqlConnection(_connectionString);
        return await connection.QueryAsync<CarrierARAnalysis>(sql, new 
        { 
            CompanyId = companyId, 
            AsOfDate = asOfDate 
        });
    }

    /// <summary>
    /// Finds claims eligible for archiving (zero AR + old enough)
    /// Based on production archive logic from ClaimAccess
    /// </summary>
    public async Task<IEnumerable<int>> FindClaimsEligibleForArchivingAsync(
        string companyId, 
        int yearsOld)
    {
        const string sql = @"
            WITH ZeroArClaims AS (
                SELECT BC.ClaimId,
                    (SELECT TOP 1 BT.TransactionDate
                     FROM BillingClaimOrders BCO
                     JOIN BillingTransaction BT ON BT.OrderId = BCO.OrderNum
                     WHERE BCO.ClaimID = BC.ClaimId
                     ORDER BY BT.TransId DESC) AS LastTransactionDate
                FROM BillingClaim BC
                JOIN BillingClaimLineItem BCLI ON BCLI.ClaimId = BC.ClaimId
                LEFT JOIN BillingLineItemCurrentAR BLICA ON BLICA.LineItemId = BCLI.LineItemId
                WHERE BC.CompanyID = @CompanyId
                GROUP BY BC.ClaimId
                HAVING SUM(ABS(ISNULL(InsAR,0)) + ABS(ISNULL(PatAR,0))) = 0
            )
            SELECT ClaimId
            FROM ZeroArClaims
            WHERE ISNULL(LastTransactionDate, '2000-01-01') < DATEADD(YEAR, -@YearsOld, GETDATE())
            ORDER BY LastTransactionDate";

        using var connection = new SqlConnection(_connectionString);
        return await connection.QueryAsync<int>(sql, new 
        { 
            CompanyId = companyId, 
            YearsOld = yearsOld 
        });
    }
}

/// <summary>
/// Aggregated AR summary for a claim
/// </summary>
public class ClaimARSummary
{
    public int ClaimId { get; set; }
    public int LineItemCount { get; set; }
    public decimal TotalInsAR { get; set; }
    public decimal TotalPatAR { get; set; }
    public decimal TotalAR { get; set; }
    public int FullyPaidLineItems { get; set; }
    public int LineItemsWithInsBalance { get; set; }
    public int LineItemsWithPatBalance { get; set; }
    
    public bool IsFullyPaid => TotalAR == 0;
    public decimal PercentPaid => LineItemCount > 0 
        ? (decimal)FullyPaidLineItems / LineItemCount * 100 
        : 0;
}

/// <summary>
/// AR summary by office over time
/// </summary>
public class OfficeARSummary
{
    public string OfficeExternalId { get; set; } = string.Empty;
    public DateTime ServiceDate { get; set; }
    public int ClaimCount { get; set; }
    public int LineItemCount { get; set; }
    public decimal TotalInsAR { get; set; }
    public decimal TotalPatAR { get; set; }
    public decimal TotalAR { get; set; }
    public decimal AvgARPerLineItem { get; set; }
}

/// <summary>
/// AR analysis by carrier
/// </summary>
public class CarrierARAnalysis
{
    public string CarrierExternalId { get; set; } = string.Empty;
    public string CarrierName { get; set; } = string.Empty;
    public int ClaimCount { get; set; }
    public int LineItemCount { get; set; }
    public decimal TotalInsAR { get; set; }
    public decimal TotalPatAR { get; set; }
    public double AvgDaysOutstanding { get; set; }
    public int Over90DaysCount { get; set; }
    public int FullyPaidCount { get; set; }
    
    public decimal PaymentRate => ClaimCount > 0 
        ? (decimal)FullyPaidCount / ClaimCount * 100 
        : 0;
}
