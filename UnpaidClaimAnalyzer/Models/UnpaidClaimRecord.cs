namespace UnpaidClaimAnalyzer.Models;

public class UnpaidClaimRecord
{
    public int ClaimId { get; set; }
    public int? LineItemId { get; set; }
    public string? ClaimNumber { get; set; }
    public DateTime ServiceDate { get; set; }
    public int DaysOutstanding { get; set; }
    
    // Carrier & Plan
    public string? CarrierName { get; set; }
    public string? PlanName { get; set; }
    
    // Patient Info
    public int? PatientAge { get; set; }
    public string? PatientSex { get; set; }
    
    // Procedure Info
    public string? ProcedureCode { get; set; }
    public string? Modifiers { get; set; }
    
    // Financial Data
    public decimal ChargeAmount { get; set; }
    public decimal AllowedAmount { get; set; }
    public decimal ActualInsPayment { get; set; }
    public decimal ActualPatPayment { get; set; }
    public decimal OutstandingAR { get; set; }
    
    // Timing
    public int ServiceDayOfWeek { get; set; }
    public int ServiceMonth { get; set; }
    
    // Flags
    public bool HasAdjustment { get; set; }
    public int NumRevisions { get; set; }
    
    // Historical Stats (from carrier/plan history)
    public decimal? AvgFinalInsPayment { get; set; }
    public decimal? AvgFinalPatPayment { get; set; }
    public decimal? AvgPaymentRate { get; set; }
    public decimal? StdDevInsPayment { get; set; }
}

public class PredictionResult
{
    public int ClaimId { get; set; }
    public int? LineItemId { get; set; }
    public decimal PredictedInsPayment { get; set; }
    public decimal PredictedPatPayment { get; set; }
    public decimal Confidence { get; set; }
    public string? Model { get; set; }
}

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
    
    // Actual vs Expected
    public decimal ActualInsPayment { get; set; }
    public decimal PredictedInsPayment { get; set; }
    public decimal InsPaymentGap { get; set; }
    
    public decimal ActualPatPayment { get; set; }
    public decimal PredictedPatPayment { get; set; }
    public decimal PatPaymentGap { get; set; }
    
    public decimal TotalGap { get; set; }
    public decimal OutstandingAR { get; set; }
    
    // Issue Classification
    public string? IssueType { get; set; }
    public decimal CorrectabilityScore { get; set; }
    public string? SuggestedAction { get; set; }
}

public class AnalysisSummary
{
    public DateTime AnalysisDate { get; set; }
    public int TotalClaimsAnalyzed { get; set; }
    public int ClaimsWithDiscrepancies { get; set; }
    public decimal TotalOutstandingAR { get; set; }
    public decimal TotalPotentialRecovery { get; set; }
    public int HighPriorityCount { get; set; }
    public int MediumPriorityCount { get; set; }
    public int LowPriorityCount { get; set; }
    
    public Dictionary<string, int> IssueTypeBreakdown { get; set; } = new();
    public Dictionary<string, decimal> CarrierARBreakdown { get; set; } = new();
}
