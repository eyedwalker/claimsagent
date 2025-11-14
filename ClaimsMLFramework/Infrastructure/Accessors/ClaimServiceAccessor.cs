using Dapper;
using Microsoft.Extensions.Logging;
using ClaimsMLFramework.Domain.Models;
using ClaimsMLFramework.Domain.Results;

namespace ClaimsMLFramework.Infrastructure.Accessors;

/// <summary>
/// Data accessor for BillingClaimLineItem table
/// Provides service line item data access
/// </summary>
public class ClaimServiceAccessor : BaseAccessor
{
    public ClaimServiceAccessor(string connectionString, ILogger<ClaimServiceAccessor> logger) 
        : base(connectionString, logger)
    {
    }

    /// <summary>
    /// Gets all service line items for a specific claim
    /// </summary>
    public async Task<Result<IEnumerable<ClaimLineItem>>> GetByClaimIdAsync(int claimId)
    {
        return await ExecuteAsync(async connection =>
        {
            const string query = @"
                SELECT 
                    LineItemId,
                    InsItemTypeId,
                    ClaimId,
                    WorkflowInstanceId,
                    CurrentState,
                    CurrentActivityReasonId,
                    OrderNum,
                    Allowance,
                    Copay,
                    InsuranceDiscount
                FROM dbo.BillingClaimLineItem
                WHERE ClaimId = @ClaimId
                ORDER BY LineItemId";

            return await connection.QueryAsync<ClaimLineItem>(query, new { ClaimId = claimId });
        }, nameof(GetByClaimIdAsync));
    }

    /// <summary>
    /// Gets line item statistics by office
    /// </summary>
    public async Task<Result<IEnumerable<LineItemStatistics>>> GetLineItemStatisticsAsync(int topN = 100)
    {
        return await ExecuteAsync(async connection =>
        {
            var query = @"
                SELECT TOP (@TopN)
                    bcd.OfficeNum,
                    COUNT(*) AS TotalLineItems,
                    AVG(bcli.Allowance + bcli.Copay) AS AvgChargeAmount,
                    AVG(bcli.Allowance) AS AvgPaymentAmount,
                    SUM(bcli.Allowance + bcli.Copay) AS TotalChargeAmount,
                    SUM(bcli.Allowance) AS TotalPaymentAmount,
                    AVG(bcli.Copay) AS AvgCopay
                FROM dbo.BillingClaimLineItem bcli
                INNER JOIN dbo.BillingClaim bc ON bcli.ClaimId = bc.ClaimId
                INNER JOIN dbo.BillingClaimData bcd ON bc.ClaimId = bcd.ClaimId
                WHERE bcd.OfficeNum IS NOT NULL
                GROUP BY bcd.OfficeNum
                ORDER BY COUNT(*) DESC";

            return await connection.QueryAsync<LineItemStatistics>(query, new { TopN = topN });
        }, nameof(GetLineItemStatisticsAsync));
    }
}

public class LineItemStatistics
{
    public string OfficeNum { get; set; } = string.Empty;
    public int TotalLineItems { get; set; }
    public decimal? AvgChargeAmount { get; set; }
    public decimal? AvgPaymentAmount { get; set; }
    public decimal? TotalChargeAmount { get; set; }
    public decimal? TotalPaymentAmount { get; set; }
    public decimal? AvgCopay { get; set; }
}
