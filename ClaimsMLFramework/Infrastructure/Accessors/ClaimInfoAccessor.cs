using Dapper;
using Microsoft.Extensions.Logging;
using ClaimsMLFramework.Domain.Models;
using ClaimsMLFramework.Domain.Results;

namespace ClaimsMLFramework.Infrastructure.Accessors;

/// <summary>
/// Data accessor for BillingClaim and BillingClaimData tables
/// Provides CRUD operations with no business logic
/// </summary>
public class ClaimInfoAccessor : BaseAccessor
{
    public ClaimInfoAccessor(string connectionString, ILogger<ClaimInfoAccessor> logger) 
        : base(connectionString, logger)
    {
    }

    /// <summary>
    /// Retrieves a claim by ID
    /// </summary>
    public async Task<Result<ClaimInfo?>> GetByIdAsync(int id)
    {
        return await ExecuteAsync(async connection =>
        {
            const string query = @"
                SELECT TOP 1
                    bc.ClaimId,
                    bc.TransNum,
                    bc.OrderInsuranceId,
                    bc.InsType,
                    bc.ServiceDate,
                    bc.ClaimDate,
                    bc.BillingDate,
                    bcd.OfficeNum,
                    bcd.AuthorizationNo,
                    bcd.CarrierId,
                    bcd.CarrierName,
                    bcd.PatientFirstName,
                    bcd.PatientLastName,
                    bcd.PatientDOB,
                    SUM(bcli.Allowance) as TotalAllowance,
                    SUM(bcli.Copay) as TotalCopay,
                    SUM(bcli.InsuranceDiscount) as TotalInsuranceDiscount
                FROM dbo.BillingClaim bc
                LEFT JOIN dbo.BillingClaimData bcd ON bc.ClaimId = bcd.ClaimId
                LEFT JOIN dbo.BillingClaimLineItem bcli ON bc.ClaimId = bcli.ClaimId
                WHERE bc.ClaimId = @Id
                GROUP BY bc.ClaimId, bc.TransNum, bc.OrderInsuranceId, bc.InsType, 
                         bc.ServiceDate, bc.ClaimDate, bc.BillingDate,
                         bcd.OfficeNum, bcd.AuthorizationNo, bcd.CarrierId, bcd.CarrierName,
                         bcd.PatientFirstName, bcd.PatientLastName, bcd.PatientDOB";

            return await connection.QueryFirstOrDefaultAsync<ClaimInfo>(query, new { Id = id });
        }, nameof(GetByIdAsync));
    }

    /// <summary>
    /// Retrieves claims within a date range with pagination
    /// </summary>
    public async Task<Result<IEnumerable<ClaimInfo>>> GetByDateRangeAsync(
        DateTime startDate, 
        DateTime endDate,
        int pageNumber = 1,
        int pageSize = 1000)
    {
        return await ExecuteAsync(async connection =>
        {
            const string query = @"
                SELECT 
                    bc.ClaimId,
                    bc.TransNum,
                    bc.OrderInsuranceId,
                    bc.ServiceDate,
                    bc.ClaimDate,
                    bc.BillingDate,
                    bcd.OfficeNum,
                    bcd.CarrierId,
                    bcd.CarrierName,
                    bcd.PatientFirstName,
                    bcd.PatientLastName,
                    SUM(bcli.Allowance) as TotalAllowance,
                    SUM(bcli.Copay) as TotalCopay
                FROM dbo.BillingClaim bc
                LEFT JOIN dbo.BillingClaimData bcd ON bc.ClaimId = bcd.ClaimId
                LEFT JOIN dbo.BillingClaimLineItem bcli ON bc.ClaimId = bcli.ClaimId
                WHERE bc.ClaimDate >= @StartDate 
                  AND bc.ClaimDate < @EndDate
                GROUP BY bc.ClaimId, bc.TransNum, bc.OrderInsuranceId, bc.ServiceDate, 
                         bc.ClaimDate, bc.BillingDate, bcd.OfficeNum, bcd.CarrierId, 
                         bcd.CarrierName, bcd.PatientFirstName, bcd.PatientLastName
                ORDER BY bc.ClaimDate DESC
                OFFSET @Offset ROWS
                FETCH NEXT @PageSize ROWS ONLY";

            var offset = (pageNumber - 1) * pageSize;
            return await connection.QueryAsync<ClaimInfo>(query, new 
            { 
                StartDate = startDate,
                EndDate = endDate,
                Offset = offset,
                PageSize = pageSize
            });
        }, nameof(GetByDateRangeAsync));
    }

    /// <summary>
    /// Gets claim statistics for analysis
    /// </summary>
    public async Task<Result<ClaimStatistics>> GetStatisticsAsync(DateTime? startDate = null, DateTime? endDate = null)
    {
        return await ExecuteAsync(async connection =>
        {
            var query = @"
                SELECT 
                    COUNT(DISTINCT bc.ClaimId) AS TotalClaims,
                    SUM(CASE WHEN bcli.Allowance > 0 THEN 1 ELSE 0 END) AS PaidClaims,
                    SUM(CASE WHEN bcli.Allowance IS NULL OR bcli.Allowance = 0 THEN 1 ELSE 0 END) AS UnpaidClaims,
                    AVG(bcli.Allowance + bcli.Copay) AS AvgChargeAmount,
                    AVG(bcli.Allowance) AS AvgPaymentAmount,
                    SUM(bcli.Allowance + bcli.Copay) AS TotalChargeAmount,
                    SUM(bcli.Allowance) AS TotalPaymentAmount,
                    MIN(bc.ClaimDate) AS EarliestClaim,
                    MAX(bc.ClaimDate) AS LatestClaim
                FROM dbo.BillingClaim bc
                LEFT JOIN dbo.BillingClaimLineItem bcli ON bc.ClaimId = bcli.ClaimId
                WHERE (@StartDate IS NULL OR bc.ClaimDate >= @StartDate)
                  AND (@EndDate IS NULL OR bc.ClaimDate < @EndDate)";

            return await connection.QueryFirstAsync<ClaimStatistics>(query, new 
            { 
                StartDate = startDate,
                EndDate = endDate
            });
        }, nameof(GetStatisticsAsync));
    }

    /// <summary>
    /// Retrieves claims by provider ID
    /// </summary>
    public async Task<Result<IEnumerable<ClaimInfo>>> GetByProviderAsync(
        string providerId,
        int pageNumber = 1,
        int pageSize = 1000)
    {
        return await ExecuteAsync(async connection =>
        {
            const string query = @"
                SELECT 
                    bc.ClaimId,
                    bc.ServiceDate,
                    bc.ClaimDate,
                    bcd.OfficeNum,
                    bcd.CarrierId,
                    bcd.CarrierName,
                    SUM(bcli.Allowance) as TotalAllowance,
                    SUM(bcli.Copay) as TotalCopay
                FROM dbo.BillingClaim bc
                LEFT JOIN dbo.BillingClaimData bcd ON bc.ClaimId = bcd.ClaimId
                LEFT JOIN dbo.BillingClaimLineItem bcli ON bc.ClaimId = bcli.ClaimId
                WHERE bcd.OfficeNum = @ProviderId
                GROUP BY bc.ClaimId, bc.ServiceDate, bc.ClaimDate, bcd.OfficeNum, bcd.CarrierId, bcd.CarrierName
                ORDER BY bc.ClaimDate DESC
                OFFSET @Offset ROWS
                FETCH NEXT @PageSize ROWS ONLY";

            var offset = (pageNumber - 1) * pageSize;
            return await connection.QueryAsync<ClaimInfo>(query, new 
            { 
                ProviderId = providerId,
                Offset = offset,
                PageSize = pageSize
            });
        }, nameof(GetByProviderAsync));
    }
}

/// <summary>
/// Aggregate statistics for claims analysis
/// </summary>
public class ClaimStatistics
{
    public int TotalClaims { get; set; }
    public int PaidClaims { get; set; }
    public int UnpaidClaims { get; set; }
    public decimal? AvgChargeAmount { get; set; }
    public decimal? AvgPaymentAmount { get; set; }
    public decimal? TotalChargeAmount { get; set; }
    public decimal? TotalPaymentAmount { get; set; }
    public DateTime? EarliestClaim { get; set; }
    public DateTime? LatestClaim { get; set; }
}
