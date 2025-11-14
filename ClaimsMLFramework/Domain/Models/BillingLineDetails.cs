namespace ClaimsMLFramework.Domain.Models;

/// <summary>
/// Represents detailed billing information for a claim line item
/// Based on production BillingLineDetails table from ClaimRepository
/// 
/// CRITICAL: This table has version history - ALWAYS filter WHERE IsCurrent = 1
/// Similar to BillingClaimData, multiple versions exist but only one is current.
/// </summary>
public class BillingLineDetails
{
    /// <summary>
    /// Internal identifier for the line detail record
    /// </summary>
    public int LineDetailId { get; set; }
    
    /// <summary>
    /// Foreign key to BillingClaimLineItem
    /// </summary>
    public int LineItemId { get; set; }
    
    /// <summary>
    /// CPT or HCPCS procedure code for the service
    /// Can be empty/null for validation checks
    /// </summary>
    public string? ProcedureCode { get; set; }
    
    /// <summary>
    /// CRITICAL: Indicates whether this is the current version of the line details.
    /// ALWAYS filter WHERE IsCurrent = 1 in queries!
    /// </summary>
    public bool IsCurrent { get; set; }
    
    /// <summary>
    /// Modifier code 1 for the procedure
    /// </summary>
    public string? ModifierCode1 { get; set; }
    
    /// <summary>
    /// Modifier code 2 for the procedure
    /// </summary>
    public string? ModifierCode2 { get; set; }
    
    /// <summary>
    /// Modifier code 3 for the procedure
    /// </summary>
    public string? ModifierCode3 { get; set; }
    
    /// <summary>
    /// Modifier code 4 for the procedure
    /// </summary>
    public string? ModifierCode4 { get; set; }
    
    /// <summary>
    /// Charged amount for this line item
    /// </summary>
    public decimal? ChargeAmount { get; set; }
    
    /// <summary>
    /// Date the service was provided
    /// </summary>
    public DateTime? ServiceDate { get; set; }
    
    /// <summary>
    /// Place of service code
    /// </summary>
    public string? PlaceOfService { get; set; }
    
    /// <summary>
    /// Quantity or units of service
    /// </summary>
    public decimal? Quantity { get; set; }
    
    /// <summary>
    /// Diagnosis pointer(s) linking to diagnosis codes
    /// </summary>
    public string? DiagnosisPointer { get; set; }
    
    /// <summary>
    /// Last modified date
    /// </summary>
    public DateTime ModifiedDate { get; set; }
    
    /// <summary>
    /// User who last modified this record
    /// </summary>
    public int UserId { get; set; }
    
    /// <summary>
    /// Indicates if procedure code is missing (validation flag)
    /// </summary>
    public bool IsProcedureCodeMissing => string.IsNullOrWhiteSpace(ProcedureCode);
}
