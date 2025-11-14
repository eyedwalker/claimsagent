namespace ClaimsMLFramework.Domain.Models;

/// <summary>
/// Represents claim payment information
/// </summary>
public class ClaimPayment
{
    public int Id { get; set; }
    public int EDI835ClaimInfoId { get; set; }
    public decimal PaidAmount { get; set; }
    public string PaymentJson { get; set; } = string.Empty;
    public int UserId { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime LastModifiedDate { get; set; }
    public int? ParentPaymentId { get; set; }
    public decimal? RemainingReceivable { get; set; }
    public bool IsLineItemArMatch { get; set; }
}
