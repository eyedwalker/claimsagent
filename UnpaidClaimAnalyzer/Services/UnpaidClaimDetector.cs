using Microsoft.Data.SqlClient;
using Dapper;
using UnpaidClaimAnalyzer.Models;

namespace UnpaidClaimAnalyzer.Services;

public class UnpaidClaimDetector
{
    private readonly string _connectionString;

    public UnpaidClaimDetector(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<List<UnpaidClaimRecord>> GetUnpaidClaimsAsync(
        decimal minOutstanding,
        int minAgeDays,
        int maxClaims)
    {
        var sql = @"
            SELECT TOP (@MaxClaims)
                bc.ClaimId,
                li.LineItemId,
                CAST(bc.ClaimId AS VARCHAR) AS ClaimNumber,
                bc.ServiceDate,
                DATEDIFF(day, bc.ServiceDate, GETDATE()) AS DaysOutstanding,
                
                -- Carrier & Plan (from BillingClaimData)
                bcd.CarrierName,
                bcd.PlanName,
                
                -- Patient Info
                DATEDIFF(year, bcd.PatientDob, bc.ServiceDate) AS PatientAge,
                bcd.PatientSex,
                
                -- Procedure Info
                bld.ProcedureCode,
                '' AS Modifiers,
                
                -- Financial Data - using transaction totals
                0 AS ChargeAmount,
                0 AS AllowedAmount,
                ISNULL(SUM(CASE WHEN t.TransTypeId = 1 THEN t.Amount ELSE 0 END), 0) AS ActualInsPayment,
                ISNULL(SUM(CASE WHEN t.TransTypeId = 2 THEN t.Amount ELSE 0 END), 0) AS ActualPatPayment,
                ISNULL(ar.InsAR, 0) + ISNULL(ar.PatAR, 0) AS OutstandingAR,
                
                -- Timing
                DATEPART(weekday, bc.ServiceDate) AS ServiceDayOfWeek,
                MONTH(bc.ServiceDate) AS ServiceMonth,
                
                -- Flags
                CASE WHEN SUM(CASE WHEN t.TransTypeId NOT IN (1,2) THEN 1 ELSE 0 END) > 0 THEN 1 ELSE 0 END AS HasAdjustment,
                
                1 AS NumRevisions
            FROM BillingClaim bc WITH (NOLOCK)
            INNER JOIN BillingClaimLineItem li WITH (NOLOCK) ON bc.ClaimId = li.ClaimId
            INNER JOIN BillingClaimData bcd WITH (NOLOCK) ON bc.ClaimId = bcd.ClaimId AND bcd.IsCurrent = 1
            INNER JOIN BillingLineDetails bld WITH (NOLOCK) ON li.LineItemId = bld.LineItemId AND bld.IsCurrent = 1
            LEFT JOIN BillingTransaction t WITH (NOLOCK) ON li.LineItemId = t.LineItemId
            LEFT JOIN BillingLineItemCurrentAR ar WITH (NOLOCK) ON li.LineItemId = ar.LineItemId
            WHERE bc.ServiceDate >= DATEADD(month, -6, GETDATE())
                AND DATEDIFF(day, bc.ServiceDate, GETDATE()) >= @MinAgeDays
                AND (ISNULL(ar.InsAR, 0) + ISNULL(ar.PatAR, 0)) >= @MinOutstanding
                AND bcd.CarrierName IS NOT NULL
            GROUP BY 
                bc.ClaimId, li.LineItemId, bc.ServiceDate,
                bcd.CarrierName, bcd.PlanName, bcd.PatientDob, bcd.PatientSex,
                bld.ProcedureCode, ar.InsAR, ar.PatAR
            ORDER BY (ISNULL(ar.InsAR, 0) + ISNULL(ar.PatAR, 0)) DESC, DATEDIFF(day, bc.ServiceDate, GETDATE()) DESC;
        ";

        using var connection = new SqlConnection(_connectionString);
        var claims = await connection.QueryAsync<UnpaidClaimRecord>(
            new CommandDefinition(
                commandText: sql,
                parameters: new { MaxClaims = maxClaims, MinOutstanding = minOutstanding, MinAgeDays = minAgeDays },
                commandTimeout: 300  // 5 minutes
            )
        );

        var claimList = claims.ToList();

        // Enrich with historical statistics (disabled for now due to performance)
        // await EnrichWithHistoricalStatsAsync(connection, claimList);

        return claimList;
    }

    private async Task EnrichWithHistoricalStatsAsync(SqlConnection connection, List<UnpaidClaimRecord> claims)
    {
        if (!claims.Any()) return;

        // Load carrier/plan stats from our previously generated file
        // For now, we'll query the database for quick averages
        var statsQuery = @"
            WITH RecentPayments AS (
                SELECT 
                    bcd.CarrierName,
                    bcd.PlanName,
                    bld.ProcedureCode,
                    AVG(t.Amount) AS AvgInsPayment,
                    STDEV(t.Amount) AS StdDevPayment
                FROM BillingClaim bc WITH (NOLOCK)
                INNER JOIN BillingClaimLineItem li WITH (NOLOCK) ON bc.ClaimId = li.ClaimId
                INNER JOIN BillingClaimData bcd WITH (NOLOCK) ON bc.ClaimId = bcd.ClaimId AND bcd.IsCurrent = 1
                INNER JOIN BillingLineDetails bld WITH (NOLOCK) ON li.LineItemId = bld.LineItemId AND bld.IsCurrent = 1
                LEFT JOIN BillingTransaction t WITH (NOLOCK) ON li.LineItemId = t.LineItemId
                WHERE bc.ServiceDate >= DATEADD(month, -6, GETDATE())
                    AND t.TransTypeId = 1
                GROUP BY bcd.CarrierName, bcd.PlanName, bld.ProcedureCode
            )
            SELECT 
                CarrierName,
                PlanName,
                ProcedureCode,
                AvgInsPayment,
                StdDevPayment
            FROM RecentPayments;
        ";

        var stats = await connection.QueryAsync<dynamic>(statsQuery);
        var statsDict = stats
            .GroupBy(s => new { CarrierName = (string)s.CarrierName, PlanName = (string)s.PlanName, ProcedureCode = (string)s.ProcedureCode })
            .ToDictionary(
                g => g.Key,
                g => g.First()
            );

        foreach (var claim in claims)
        {
            var key = new { claim.CarrierName, claim.PlanName, claim.ProcedureCode };
            if (statsDict.TryGetValue(key, out var stat))
            {
                claim.AvgFinalInsPayment = stat.AvgInsPayment ?? 0m;
                claim.StdDevInsPayment = stat.StdDevPayment ?? 0m;
            }
        }
    }
}
