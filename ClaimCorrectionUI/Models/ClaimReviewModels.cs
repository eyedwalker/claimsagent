namespace ClaimCorrectionUI.Models;

public class ClaimDiscrepancy
{
    public int ClaimId { get; set; }
    public int? LineItemId { get; set; }
    public string? ClaimNumber { get; set; }
    public DateTime ServiceDate { get; set; }
    public int DaysOutstanding { get; set; }
    
    public string? CarrierName { get; set; }
    public string? ProcedureCode { get; set; }
    public string? Modifiers { get; set; }
    
    public decimal ActualInsPayment { get; set; }
    public decimal PredictedInsPayment { get; set; }
    public decimal InsPaymentGap { get; set; }
    
    public decimal ActualPatPayment { get; set; }
    public decimal PredictedPatPayment { get; set; }
    public decimal PatPaymentGap { get; set; }
    
    public decimal TotalGap { get; set; }
    public decimal OutstandingAR { get; set; }
    
    public string? IssueType { get; set; }
    public decimal CorrectabilityScore { get; set; }
    public string? SuggestedAction { get; set; }
    
    // Review status
    public ReviewStatus Status { get; set; } = ReviewStatus.Pending;
    public string? ReviewNotes { get; set; }
}

public enum ReviewStatus
{
    Pending,
    Accepted,
    Rejected,
    Modified,
    Implemented
}

public class ClaimRecommendation
{
    public int RecommendationId { get; set; }
    public int ClaimId { get; set; }
    public int? LineItemId { get; set; }
    
    public string? IssueType { get; set; }
    public string? CurrentValue { get; set; }
    public string? RecommendedValue { get; set; }
    public string? RecommendedAction { get; set; }
    
    public decimal Confidence { get; set; }
    public decimal ExpectedPaymentIncrease { get; set; }
    public string? Reasoning { get; set; }
    
    public DateTime GeneratedDate { get; set; }
    public ReviewStatus Status { get; set; } = ReviewStatus.Pending;
    public string? ReviewedBy { get; set; }
    public DateTime? ReviewedDate { get; set; }
}

public class ReviewDashboardStats
{
    public int TotalPending { get; set; }
    public int TotalAccepted { get; set; }
    public int TotalRejected { get; set; }
    public decimal TotalPotentialRecovery { get; set; }
    public decimal AcceptedRecovery { get; set; }
    public decimal AcceptanceRate { get; set; }
    public Dictionary<string, int> IssueTypeBreakdown { get; set; } = new();
}

public class ClaimCorrectionAction
{
    public int ClaimId { get; set; }
    public int? LineItemId { get; set; }
    public string? ClaimNumber { get; set; }
    public string? Action { get; set; }
    public string? Field { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? Reason { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTime ApprovedDate { get; set; }
}
