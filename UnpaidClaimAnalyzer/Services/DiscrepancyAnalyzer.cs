using UnpaidClaimAnalyzer.Models;

namespace UnpaidClaimAnalyzer.Services;

public class DiscrepancyAnalyzer
{
    private const decimal MinimumGapThreshold = 10.00m;

    public List<ClaimDiscrepancy> AnalyzeDiscrepancies(
        List<UnpaidClaimRecord> claims,
        List<PredictionResult> predictions)
    {
        var discrepancies = new List<ClaimDiscrepancy>();

        foreach (var claim in claims)
        {
            var prediction = predictions.FirstOrDefault(p =>
                p.ClaimId == claim.ClaimId &&
                p.LineItemId == claim.LineItemId);

            if (prediction == null) continue;

            var insGap = prediction.PredictedInsPayment - claim.ActualInsPayment;
            var patGap = prediction.PredictedPatPayment - claim.ActualPatPayment;
            var totalGap = insGap + patGap;

            // Only flag significant discrepancies
            if (Math.Abs(totalGap) < MinimumGapThreshold) continue;

            var discrepancy = new ClaimDiscrepancy
            {
                ClaimId = claim.ClaimId,
                LineItemId = claim.LineItemId,
                ClaimNumber = claim.ClaimNumber,
                ServiceDate = claim.ServiceDate,
                DaysOutstanding = claim.DaysOutstanding,
                CarrierName = claim.CarrierName,
                ProcedureCode = claim.ProcedureCode,
                Modifiers = claim.Modifiers,
                ActualInsPayment = claim.ActualInsPayment,
                PredictedInsPayment = prediction.PredictedInsPayment,
                InsPaymentGap = insGap,
                ActualPatPayment = claim.ActualPatPayment,
                PredictedPatPayment = prediction.PredictedPatPayment,
                PatPaymentGap = patGap,
                TotalGap = totalGap,
                OutstandingAR = claim.OutstandingAR
            };

            // Classify issue and suggest action
            ClassifyIssue(discrepancy, claim);
            CalculateCorrectabilityScore(discrepancy, claim, prediction);

            discrepancies.Add(discrepancy);
        }

        return discrepancies;
    }

    private void ClassifyIssue(ClaimDiscrepancy discrepancy, UnpaidClaimRecord claim)
    {
        // Rule-based issue classification
        if (claim.ActualInsPayment == 0 && claim.ActualPatPayment == 0)
        {
            if (claim.DaysOutstanding > 90)
            {
                discrepancy.IssueType = "TIMELY_FILING";
                discrepancy.SuggestedAction = "Review timely filing limits with carrier";
            }
            else if (string.IsNullOrEmpty(claim.Modifiers))
            {
                discrepancy.IssueType = "MISSING_MODIFIER";
                discrepancy.SuggestedAction = "Review procedure for required modifiers";
            }
            else if (claim.NumRevisions == 0)
            {
                discrepancy.IssueType = "CLAIM_NOT_SUBMITTED";
                discrepancy.SuggestedAction = "Verify claim submission status";
            }
            else
            {
                discrepancy.IssueType = "CLAIM_DENIED";
                discrepancy.SuggestedAction = "Review denial reason and resubmit with corrections";
            }
        }
        else if (claim.ActualInsPayment > 0 && claim.ActualInsPayment < discrepancy.PredictedInsPayment * 0.5m)
        {
            discrepancy.IssueType = "UNDERPAYMENT";
            discrepancy.SuggestedAction = "Appeal underpayment with carrier";
        }
        else if (claim.OutstandingAR > discrepancy.PredictedPatPayment)
        {
            discrepancy.IssueType = "PATIENT_BALANCE_DUE";
            discrepancy.SuggestedAction = "Send patient statement";
        }
        else if (claim.HasAdjustment)
        {
            discrepancy.IssueType = "INCORRECT_ADJUSTMENT";
            discrepancy.SuggestedAction = "Review adjustment codes and amounts";
        }
        else
        {
            discrepancy.IssueType = "PAYMENT_PENDING";
            discrepancy.SuggestedAction = "Follow up with carrier for payment status";
        }
    }

    private void CalculateCorrectabilityScore(
        ClaimDiscrepancy discrepancy,
        UnpaidClaimRecord claim,
        PredictionResult prediction)
    {
        var score = 0.0m;

        // Base score from prediction confidence
        score += prediction.Confidence * 40m;

        // Increase score for recent claims (more likely to be fixable)
        if (claim.DaysOutstanding < 60)
            score += 20m;
        else if (claim.DaysOutstanding < 90)
            score += 10m;

        // Increase score for claims with no payments yet (clear case)
        if (claim.ActualInsPayment == 0 && claim.ActualPatPayment == 0)
            score += 20m;
        else if (claim.ActualInsPayment > 0 && claim.ActualInsPayment < discrepancy.PredictedInsPayment * 0.5m)
            score += 15m;

        // Increase score if we have historical data
        if (claim.AvgFinalInsPayment.HasValue && claim.AvgFinalInsPayment > 0)
            score += 10m;

        // Decrease score for old claims (timely filing risk)
        if (claim.DaysOutstanding > 120)
            score -= 20m;

        // Decrease score if multiple revisions (complex issue)
        if (claim.NumRevisions > 3)
            score -= 10m;

        // Normalize to 0-1 range
        discrepancy.CorrectabilityScore = Math.Max(0m, Math.Min(1m, score / 100m));
    }
}
