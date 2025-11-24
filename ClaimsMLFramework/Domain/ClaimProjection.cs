namespace ClaimsMLFramework.Domain;

/// <summary>
/// Represents a projected claim with predicted payments and costs
/// </summary>
public class ClaimProjection
{
    public string? CarrierName { get; set; }
    public string? PlanName { get; set; }
    public DateTime ServiceDate { get; set; }
    public int ServiceYear => ServiceDate.Year;
    public string? PatientId { get; set; }
    public int? PatientAge { get; set; }
    public string? PatientSex { get; set; }
    
    public List<LineItemProjection> LineItems { get; set; } = new();
    
    // Aggregated totals
    public decimal TotalCharges => LineItems.Sum(li => li.ChargeAmount);
    public decimal TotalPredictedInsPayment => LineItems.Sum(li => li.PredictedInsPayment);
    public decimal TotalPredictedPatPayment => LineItems.Sum(li => li.PredictedPatPayment);
    public decimal TotalPredictedPayment => TotalPredictedInsPayment + TotalPredictedPatPayment;
    public decimal TotalPredictedCopay => LineItems.Sum(li => li.PredictedCopay);
    public decimal TotalPredictedAdjustment => LineItems.Sum(li => li.PredictedAdjustment);
    public decimal TotalExpectedAR => TotalCharges - TotalPredictedPayment - TotalPredictedAdjustment;
    
    // Statistics
    public decimal AvgConfidence => LineItems.Any() ? LineItems.Average(li => li.Confidence) : 0;
    public int LineItemCount => LineItems.Count;
    public bool HasHighRiskItems => LineItems.Any(li => li.DenialRisk > 0.3m);
    
    // Variance metrics
    public decimal ExpectedPaymentRate => TotalCharges > 0 ? (TotalPredictedPayment / TotalCharges) * 100 : 0;
}

/// <summary>
/// Represents a projected line item with ML predictions
/// </summary>
public class LineItemProjection
{
    // Input data
    public string? ProcedureCode { get; set; }
    public string? ModifierCode { get; set; }
    public decimal ChargeAmount { get; set; }
    public int Quantity { get; set; } = 1;
    public string? PlaceOfService { get; set; }
    
    // ML Predictions
    public decimal PredictedInsPayment { get; set; }
    public decimal PredictedPatPayment { get; set; }
    public decimal PredictedCopay { get; set; }
    public decimal PredictedAdjustment { get; set; }
    public decimal PredictedAllowance { get; set; }
    public decimal Confidence { get; set; }
    public decimal DenialRisk { get; set; }
    
    // Historical benchmarks
    public decimal HistoricalAvgInsPayment { get; set; }
    public decimal HistoricalAvgPatPayment { get; set; }
    public decimal HistoricalPaymentRate { get; set; }
    public decimal HistoricalStdDev { get; set; }
    public int HistoricalSampleSize { get; set; }
    
    // Variance analysis
    public decimal PredictedPaymentRate => ChargeAmount > 0 ? ((PredictedInsPayment + PredictedPatPayment) / ChargeAmount) * 100 : 0;
    public decimal VarianceFromHistorical => PredictedInsPayment - HistoricalAvgInsPayment;
    public decimal VariancePct => HistoricalAvgInsPayment > 0 ? (VarianceFromHistorical / HistoricalAvgInsPayment) * 100 : 0;
    public bool IsHighVariance => Math.Abs(VariancePct) > 20;
    
    // Recommendations
    public List<string> Recommendations { get; set; } = new();
    public string? RiskLevel { get; set; }
}

/// <summary>
/// Input for building a claim projection
/// </summary>
public class ClaimProjectionRequest
{
    public string? CarrierName { get; set; }
    public string? PlanName { get; set; }
    public DateTime ServiceDate { get; set; }
    public int? PatientAge { get; set; }
    public string? PatientSex { get; set; }
    
    public List<LineItemRequest> LineItems { get; set; } = new();
}

/// <summary>
/// Input for a line item projection
/// </summary>
public class LineItemRequest
{
    public string? ProcedureCode { get; set; }
    public string? ModifierCode { get; set; }
    public decimal ChargeAmount { get; set; }
    public int Quantity { get; set; } = 1;
    public string? PlaceOfService { get; set; }
}
