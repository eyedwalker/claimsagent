namespace ClaimsMLFramework.Domain.Models;

/// <summary>
/// Represents a line item within a billing claim
/// Based on production BillingClaimLineItem table from ClaimRepository and ClaimAccess
/// Each claim can have multiple line items (one per service/procedure)
/// </summary>
public class BillingClaimLineItem
{
    /// <summary>
    /// Internal identifier for the line item
    /// </summary>
    public int LineItemId { get; set; }
    
    /// <summary>
    /// Foreign key to BillingClaim
    /// </summary>
    public int ClaimId { get; set; }
    
    /// <summary>
    /// Foreign key to Order table
    /// Links this line item to an order
    /// </summary>
    public int? OrderNum { get; set; }
    
    /// <summary>
    /// Current workflow state of the line item
    /// Examples: 'On Hold', 'Submitted', 'Paid', 'Cancelled', 'Void', 'Ready to Bill'
    /// </summary>
    public string CurrentState { get; set; } = string.Empty;
    
    /// <summary>
    /// Workflow instance ID linking to the workflow engine
    /// Foreign key to WFActivity/WFEvent system
    /// </summary>
    public int? WorkflowInstanceId { get; set; }
    
    /// <summary>
    /// Line item number or sequence within the claim
    /// </summary>
    public int? LineNumber { get; set; }
    
    /// <summary>
    /// Type of service (Exam, Frame, Lens, Contact Lens, etc.)
    /// </summary>
    public string? ServiceType { get; set; }
    
    /// <summary>
    /// Date the service was provided
    /// </summary>
    public DateTime? ServiceDate { get; set; }
    
    /// <summary>
    /// Charged amount for this line item
    /// </summary>
    public decimal? ChargeAmount { get; set; }
    
    /// <summary>
    /// Allowance amount (what insurance allows)
    /// </summary>
    public decimal? AllowanceAmount { get; set; }
    
    /// <summary>
    /// Copay amount
    /// </summary>
    public decimal? CopayAmount { get; set; }
    
    /// <summary>
    /// Insurance discount amount
    /// </summary>
    public decimal? InsuranceDiscountAmount { get; set; }
    
    /// <summary>
    /// Amount paid by insurance
    /// </summary>
    public decimal? InsurancePaidAmount { get; set; }
    
    /// <summary>
    /// Amount paid by patient
    /// </summary>
    public decimal? PatientPaidAmount { get; set; }
    
    /// <summary>
    /// Tax amount
    /// </summary>
    public decimal? TaxAmount { get; set; }
    
    /// <summary>
    /// Created date
    /// </summary>
    public DateTime CreatedDate { get; set; }
    
    /// <summary>
    /// Last modified date
    /// </summary>
    public DateTime ModifiedDate { get; set; }
    
    /// <summary>
    /// User who created this record
    /// </summary>
    public int? CreatedByUserId { get; set; }
    
    /// <summary>
    /// User who last modified this record
    /// </summary>
    public int? ModifiedByUserId { get; set; }
    
    /// <summary>
    /// Related line details (procedure codes, modifiers, etc.)
    /// Query with WHERE IsCurrent = 1
    /// </summary>
    public BillingLineDetails? LineDetails { get; set; }
    
    /// <summary>
    /// Current AR for this line item
    /// </summary>
    public BillingLineItemCurrentAR? CurrentAR { get; set; }
    
    /// <summary>
    /// Indicates if this line item is in a cancelled or void state
    /// </summary>
    public bool IsCancelledOrVoid => CurrentState?.ToUpper() is "CANCELLED" or "VOID";
    
    /// <summary>
    /// Indicates if this line item is on hold
    /// </summary>
    public bool IsOnHold => CurrentState?.Equals("On Hold", StringComparison.OrdinalIgnoreCase) == true;
}
