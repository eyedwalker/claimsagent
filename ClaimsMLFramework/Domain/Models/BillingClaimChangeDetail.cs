namespace ClaimsMLFramework.Domain.Models;

/// <summary>
/// Represents individual field changes in a billing claim
/// Based on Eyefinity.Access.Claim.Interface.Models.BillingClaimChangeDetail
/// Used for audit trail and change pattern analysis
/// </summary>
public class BillingClaimChangeDetail
{
    /// <summary>
    /// Internal identifier for the change detail record
    /// </summary>
    public int BillingClaimChangeDetailInternalId { get; set; }
    
    /// <summary>
    /// Internal identifier linking to the change history record
    /// </summary>
    public int BillingClaimChangeHistoryInternalId { get; set; }
    
    /// <summary>
    /// Internal identifier of the claim that was changed
    /// </summary>
    public int ClaimInternalId { get; set; }
    
    /// <summary>
    /// Internal identifier of the workflow event that triggered this change
    /// </summary>
    public int WFEventInternalId { get; set; }
    
    /// <summary>
    /// UTC timestamp when the change was recorded
    /// </summary>
    public DateTime CreatedUtc { get; set; }
    
    /// <summary>
    /// Code identifying which field was changed (e.g., "CarrierId", "PatientFirstName")
    /// </summary>
    public string Code { get; set; } = string.Empty;
    
    /// <summary>
    /// Human-readable name of the field that was changed
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;
    
    /// <summary>
    /// The value before the change
    /// </summary>
    public string OldValue { get; set; } = string.Empty;
    
    /// <summary>
    /// The new value after the change
    /// </summary>
    public string NewValue { get; set; } = string.Empty;
}
