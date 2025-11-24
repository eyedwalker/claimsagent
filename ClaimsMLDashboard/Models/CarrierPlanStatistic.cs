namespace ClaimsMLDashboard.Models;

/// <summary>
/// Carrier and plan payment statistics from feature extraction
/// </summary>
public class CarrierPlanStatistic
{
    public string CarrierName { get; set; } = string.Empty;
    public string PlanName { get; set; } = string.Empty;
    public string ProcedureCode { get; set; } = string.Empty;
    public int ServiceYear { get; set; }
    public int ClaimCount { get; set; }
    public int LineItemCount { get; set; }
    public decimal AvgChargeAmount { get; set; }
    public decimal AvgRetail { get; set; }
    public decimal AvgAllowance { get; set; }
    public decimal AvgCopay { get; set; }
    public decimal AvgFinalInsPayment { get; set; }
    public decimal AvgFinalPatPayment { get; set; }
    public decimal AvgTotalPaid { get; set; }
    public decimal AvgPaymentRate { get; set; }
    public decimal StdDevPaymentRate { get; set; }
    public decimal StdDevInsPayment { get; set; }
    public decimal AdjustmentRate { get; set; }
    public decimal OutstandingRate { get; set; }
    public decimal AvgDaysToPayment { get; set; }
    public int HighVarianceCount { get; set; }
}
