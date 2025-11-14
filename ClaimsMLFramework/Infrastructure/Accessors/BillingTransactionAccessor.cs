using Dapper;
using Microsoft.Extensions.Logging;
using ClaimsMLFramework.Domain.Models;
using ClaimsMLFramework.Domain.Results;

namespace ClaimsMLFramework.Infrastructure.Accessors;

/// <summary>
/// Data accessor for BillingTransaction table
/// CRITICAL: This table contains actual payment transactions and AR tracking
/// </summary>
public class BillingTransactionAccessor : BaseAccessor
{
    public BillingTransactionAccessor(string connectionString, ILogger<BillingTransactionAccessor> logger) 
        : base(connectionString, logger)
    {
    }

    /// <summary>
    /// Gets transactions for a specific line item
    /// </summary>
    public async Task<Result<IEnumerable<BillingTransaction>>> GetByLineItemIdAsync(int lineItemId)
    {
        return await ExecuteAsync(async connection =>
        {
            const string query = @"
                SELECT 
                    bt.TransId,
                    bt.LineItemId,
                    bt.OrderId,
                    bt.TransactionDate,
                    bt.TransTypeId,
                    bt.InsAR,
                    bt.PatAR,
                    bt.InsDeltaAR,
                    bt.PatDeltaAR,
                    bt.IsVoid,
                    bt.AdjustmentReasonID,
                    btt.Description as TransactionTypeDescription
                FROM dbo.BillingTransaction bt
                JOIN dbo.BillingTransactionType btt ON btt.ID = bt.TransTypeId
                WHERE bt.LineItemId = @LineItemId
                  AND bt.IsVoid = 0
                ORDER BY bt.TransactionDate";

            return await connection.QueryAsync<BillingTransaction>(query, new { LineItemId = lineItemId });
        }, nameof(GetByLineItemIdAsync));
    }

    /// <summary>
    /// Gets transactions by date range with full claim details
    /// Based on your SQL query structure
    /// </summary>
    public async Task<Result<IEnumerable<BillingTransaction>>> GetTransactionsWithDetailsAsync(
        DateTime startDate,
        DateTime endDate,
        int pageNumber = 1,
        int pageSize = 10000)
    {
        return await ExecuteAsync(async connection =>
        {
            const string query = @"
                SELECT 
                    bt.TransId,
                    bt.LineItemId as LineItemId,
                    bt.OrderId,
                    bt.TransactionDate,
                    btt.Description as TransactionTypeDescription,
                    bt.InsAR,
                    bt.PatAR,
                    bt.InsDeltaAR,
                    bt.PatDeltaAR,
                    bcd.OfficeNum,
                    bcli.ItemID,
                    bcli.ItemDescription,
                    it.description as ItemType,
                    bt.TransTypeId,
                    bt.IsVoid,
                    bcli.CurrentState,
                    bcli.Allowance,
                    bcli.Copay,
                    bcli.InsuranceDiscount,
                    bcli.Retail,
                    bcli.BilledDate,
                    bcli.PaidAmount,
                    bcli.RetailDiscount
                FROM dbo.BillingTransaction bt
                JOIN dbo.BillingTransactionType btt ON btt.ID = bt.TransTypeId
                JOIN dbo.BillingClaimLineItem bcli ON bcli.LineItemId = bt.LineItemId
                JOIN dbo.itemtype it ON it.itemtype = bcli.InsItemTypeId
                JOIN dbo.BillingClaimData bcd ON bcli.ClaimId = bcd.ClaimId AND bcd.IsCurrent = 1
                WHERE bt.TransactionDate >= @StartDate 
                  AND bt.TransactionDate < @EndDate
                  AND bt.IsVoid = 0
                ORDER BY bt.TransactionDate DESC
                OFFSET @Offset ROWS
                FETCH NEXT @PageSize ROWS ONLY";

            var offset = (pageNumber - 1) * pageSize;
            return await connection.QueryAsync<BillingTransaction>(query, new 
            { 
                StartDate = startDate,
                EndDate = endDate,
                Offset = offset,
                PageSize = pageSize
            });
        }, nameof(GetTransactionsWithDetailsAsync));
    }

    /// <summary>
    /// Gets payment statistics by office
    /// Calculates actual payments from AR delta changes
    /// </summary>
    public async Task<Result<IEnumerable<PaymentStatistics>>> GetPaymentStatisticsByOfficeAsync(
        DateTime startDate,
        DateTime endDate,
        int topN = 100)
    {
        return await ExecuteAsync(async connection =>
        {
            var query = @"
                SELECT TOP (@TopN)
                    bcd.OfficeNum,
                    COUNT(DISTINCT bt.TransId) AS TotalTransactions,
                    COUNT(DISTINCT bcli.ClaimId) AS TotalClaims,
                    SUM(ABS(bt.InsDeltaAR)) AS TotalInsurancePayments,
                    SUM(ABS(bt.PatDeltaAR)) AS TotalPatientPayments,
                    SUM(ABS(bt.InsDeltaAR) + ABS(bt.PatDeltaAR)) AS TotalPayments,
                    AVG(ABS(bt.InsDeltaAR)) AS AvgInsurancePayment,
                    AVG(ABS(bt.PatDeltaAR)) AS AvgPatientPayment,
                    SUM(bcli.Allowance) AS TotalAllowance,
                    SUM(bcli.Copay) AS TotalCopay
                FROM dbo.BillingTransaction bt
                JOIN dbo.BillingClaimLineItem bcli ON bcli.LineItemId = bt.LineItemId
                JOIN dbo.BillingClaimData bcd ON bcli.ClaimId = bcd.ClaimId AND bcd.IsCurrent = 1
                WHERE bt.TransactionDate >= @StartDate 
                  AND bt.TransactionDate < @EndDate
                  AND bt.IsVoid = 0
                  AND bcd.OfficeNum IS NOT NULL
                GROUP BY bcd.OfficeNum
                ORDER BY SUM(ABS(bt.InsDeltaAR) + ABS(bt.PatDeltaAR)) DESC";

            return await connection.QueryAsync<PaymentStatistics>(query, new 
            { 
                StartDate = startDate,
                EndDate = endDate,
                TopN = topN 
            });
        }, nameof(GetPaymentStatisticsByOfficeAsync));
    }

    /// <summary>
    /// Gets AR (Accounts Receivable) summary for analysis
    /// </summary>
    public async Task<Result<ARSummary>> GetARSummaryAsync(DateTime? startDate = null, DateTime? endDate = null)
    {
        return await ExecuteAsync(async connection =>
        {
            var query = @"
                SELECT 
                    COUNT(DISTINCT TransId) AS TotalTransactions,
                    SUM(CASE WHEN InsDeltaAR < 0 THEN 1 ELSE 0 END) AS InsurancePaymentCount,
                    SUM(CASE WHEN PatDeltaAR < 0 THEN 1 ELSE 0 END) AS PatientPaymentCount,
                    SUM(ABS(InsDeltaAR)) AS TotalInsurancePayments,
                    SUM(ABS(PatDeltaAR)) AS TotalPatientPayments,
                    AVG(InsAR) AS AvgInsuranceAR,
                    AVG(PatAR) AS AvgPatientAR,
                    MIN(TransactionDate) AS EarliestTransaction,
                    MAX(TransactionDate) AS LatestTransaction
                FROM dbo.BillingTransaction
                WHERE IsVoid = 0
                  AND (@StartDate IS NULL OR TransactionDate >= @StartDate)
                  AND (@EndDate IS NULL OR TransactionDate < @EndDate)";

            return await connection.QueryFirstAsync<ARSummary>(query, new 
            { 
                StartDate = startDate,
                EndDate = endDate
            });
        }, nameof(GetARSummaryAsync));
    }
}

public class PaymentStatistics
{
    public string OfficeNum { get; set; } = string.Empty;
    public int TotalTransactions { get; set; }
    public int TotalClaims { get; set; }
    public decimal? TotalInsurancePayments { get; set; }
    public decimal? TotalPatientPayments { get; set; }
    public decimal? TotalPayments { get; set; }
    public decimal? AvgInsurancePayment { get; set; }
    public decimal? AvgPatientPayment { get; set; }
    public decimal? TotalAllowance { get; set; }
    public decimal? TotalCopay { get; set; }
}

public class ARSummary
{
    public int TotalTransactions { get; set; }
    public int InsurancePaymentCount { get; set; }
    public int PatientPaymentCount { get; set; }
    public decimal? TotalInsurancePayments { get; set; }
    public decimal? TotalPatientPayments { get; set; }
    public decimal? AvgInsuranceAR { get; set; }
    public decimal? AvgPatientAR { get; set; }
    public DateTime? EarliestTransaction { get; set; }
    public DateTime? LatestTransaction { get; set; }
}
