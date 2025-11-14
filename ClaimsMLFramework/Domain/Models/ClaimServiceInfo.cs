namespace ClaimsMLFramework.Domain.Models;

/// <summary>
/// Represents claim service line items from BillingClaimLineItem table
/// </summary>
public class ClaimLineItem
{
    public int LineItemId { get; set; }
    public int? InsItemTypeId { get; set; }
    public int ClaimId { get; set; }
    public int WorkflowInstanceId { get; set; }
    public string? CurrentState { get; set; }
    public int? CurrentActivityReasonId { get; set; }
    public int? OrderNum { get; set; }
    public decimal Allowance { get; set; }
    public decimal Copay { get; set; }
    public decimal InsuranceDiscount { get; set; }
    
    // Financial fields
    public decimal? ChargeAmount { get; set; }
    public decimal? PaymentAmount { get; set; }
    public decimal? DeductibleAmount { get; set; }
}
