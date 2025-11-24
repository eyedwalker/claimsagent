using ClaimCorrectionUI.Models;
using System.Globalization;

namespace ClaimCorrectionUI.Services;

public class ClaimReviewService
{
    private readonly string _dataDirectory;
    private List<ClaimDiscrepancy> _claims = new();

    public ClaimReviewService()
    {
        // Point to the UnpaidClaimAnalyzer output directory
        _dataDirectory = Path.Combine(
            Directory.GetCurrentDirectory(),
            "..", "..", "UnpaidClaimAnalyzer", "analysis_output"
        );
    }

    public async Task<List<ClaimDiscrepancy>> LoadClaimsAsync()
    {
        if (_claims.Any()) return _claims;

        // Find the most recent discrepancies file
        var files = Directory.GetFiles(_dataDirectory, "claim_discrepancies_*.csv")
            .OrderByDescending(f => f)
            .ToList();

        if (!files.Any())
        {
            throw new FileNotFoundException("No claim discrepancy files found");
        }

        var latestFile = files.First();
        _claims = await LoadFromCsvAsync(latestFile);
        
        return _claims;
    }

    private async Task<List<ClaimDiscrepancy>> LoadFromCsvAsync(string filePath)
    {
        var claims = new List<ClaimDiscrepancy>();
        var lines = await File.ReadAllLinesAsync(filePath);

        // Skip header
        for (int i = 1; i < lines.Length; i++)
        {
            var parts = lines[i].Split(',');
            if (parts.Length < 19) continue;

            claims.Add(new ClaimDiscrepancy
            {
                ClaimId = int.Parse(parts[0]),
                LineItemId = string.IsNullOrEmpty(parts[1]) ? null : int.Parse(parts[1]),
                ClaimNumber = parts[2],
                ServiceDate = DateTime.Parse(parts[3]),
                DaysOutstanding = int.Parse(parts[4]),
                CarrierName = parts[5],
                ProcedureCode = parts[6],
                Modifiers = parts[7],
                ActualInsPayment = decimal.Parse(parts[8]),
                PredictedInsPayment = decimal.Parse(parts[9]),
                InsPaymentGap = decimal.Parse(parts[10]),
                ActualPatPayment = decimal.Parse(parts[11]),
                PredictedPatPayment = decimal.Parse(parts[12]),
                PatPaymentGap = decimal.Parse(parts[13]),
                TotalGap = decimal.Parse(parts[14]),
                OutstandingAR = decimal.Parse(parts[15]),
                IssueType = parts[16],
                CorrectabilityScore = decimal.Parse(parts[17]),
                SuggestedAction = parts[18]
            });
        }

        return claims;
    }

    public async Task<ReviewDashboardStats> GetDashboardStatsAsync()
    {
        if (!_claims.Any()) await LoadClaimsAsync();

        return new ReviewDashboardStats
        {
            TotalPending = _claims.Count(c => c.Status == ReviewStatus.Pending),
            TotalAccepted = _claims.Count(c => c.Status == ReviewStatus.Accepted),
            TotalRejected = _claims.Count(c => c.Status == ReviewStatus.Rejected),
            TotalPotentialRecovery = _claims.Where(c => c.TotalGap > 0).Sum(c => c.TotalGap),
            AcceptedRecovery = _claims.Where(c => c.Status == ReviewStatus.Accepted && c.TotalGap > 0).Sum(c => c.TotalGap),
            AcceptanceRate = _claims.Any() ? 
                (decimal)_claims.Count(c => c.Status == ReviewStatus.Accepted) / _claims.Count * 100 : 0,
            IssueTypeBreakdown = _claims
                .GroupBy(c => c.IssueType ?? "Unknown")
                .ToDictionary(g => g.Key, g => g.Count())
        };
    }

    public async Task<List<ClaimDiscrepancy>> GetPendingClaimsAsync(string? carrierFilter = null, string? issueFilter = null)
    {
        if (!_claims.Any()) await LoadClaimsAsync();

        var query = _claims.Where(c => c.Status == ReviewStatus.Pending).AsEnumerable();

        if (!string.IsNullOrEmpty(carrierFilter) && carrierFilter != "All")
            query = query.Where(c => c.CarrierName == carrierFilter);

        if (!string.IsNullOrEmpty(issueFilter) && issueFilter != "All")
            query = query.Where(c => c.IssueType == issueFilter);

        return query.OrderByDescending(c => c.CorrectabilityScore)
            .ThenByDescending(c => Math.Abs(c.TotalGap))
            .ToList();
    }

    public async Task AcceptClaimAsync(int claimId, string reviewedBy, string? notes = null)
    {
        var claim = _claims.FirstOrDefault(c => c.ClaimId == claimId);
        if (claim != null)
        {
            claim.Status = ReviewStatus.Accepted;
            claim.ReviewNotes = notes;
        }
    }

    public async Task RejectClaimAsync(int claimId, string reviewedBy, string? notes = null)
    {
        var claim = _claims.FirstOrDefault(c => c.ClaimId == claimId);
        if (claim != null)
        {
            claim.Status = ReviewStatus.Rejected;
            claim.ReviewNotes = notes;
        }
    }

    public List<string> GetUniqueCarriers()
    {
        return _claims.Select(c => c.CarrierName ?? "Unknown")
            .Distinct()
            .OrderBy(c => c)
            .ToList();
    }

    public List<string> GetUniqueIssueTypes()
    {
        return _claims.Select(c => c.IssueType ?? "Unknown")
            .Distinct()
            .OrderBy(i => i)
            .ToList();
    }
}
