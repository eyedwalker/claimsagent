namespace ClaimsMLFramework.Domain.Models;

/// <summary>
/// Represents a change history record for a billing claim
/// Parent record for BillingClaimChangeDetail
/// </summary>
public class BillingClaimChangeHistory
{
    /// <summary>
    /// Internal identifier for the change history record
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
    /// Collection of individual field changes associated with this history record
    /// </summary>
    public List<BillingClaimChangeDetail> ChangeDetails { get; set; } = new();
}
