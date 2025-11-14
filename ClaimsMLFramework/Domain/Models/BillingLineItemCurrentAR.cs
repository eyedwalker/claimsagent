namespace ClaimsMLFramework.Domain.Models;

/// <summary>
/// Represents the current accounts receivable (AR) for a billing claim line item
/// Based on Eyefinity Tables.BillingLineItemCurrentAR
/// 
/// CRITICAL: This table stores CURRENT AR values for fast queries.
/// For full transaction history, use BillingTransaction table.
/// 
/// This is a "materialized view" pattern - it's updated whenever transactions occur
/// to maintain a current snapshot of AR without scanning the full transaction history.
/// </summary>
/// <remarks>
/// BillingTransaction table is the financial ledger of a claim. It has the entire history 
/// of every transaction that is made to a line item. On the other hand, BillingLineItemCurrentAR 
/// always has the latest AR values for a line item. When we want to query for the latest AR, 
/// we use this table.
/// </remarks>
public class BillingLineItemCurrentAR
{
    /// <summary>
    /// Billing claim line item id from BillingClaimLineItem
    /// Foreign key to BillingClaimLineItem.LineItemId
    /// </summary>
    public int LineItemId { get; set; }
    
    /// <summary>
    /// Insurance Amount Receivable for the line item
    /// This is the amount still owed by the insurance carrier
    /// </summary>
    public decimal InsAR { get; set; }
    
    /// <summary>
    /// Patient Amount Receivable for the line item
    /// This is the amount still owed by the patient (copay, deductible, etc.)
    /// </summary>
    public decimal PatAR { get; set; }
    
    /// <summary>
    /// Calculated total AR for the line item (Insurance + Patient)
    /// </summary>
    public decimal TotalAR => Math.Abs(InsAR) + Math.Abs(PatAR);
    
    /// <summary>
    /// Indicates if this line item has been fully paid (zero AR)
    /// </summary>
    public bool IsFullyPaid => TotalAR == 0;
    
    /// <summary>
    /// Indicates if there is an outstanding insurance balance
    /// </summary>
    public bool HasInsuranceBalance => InsAR != 0;
    
    /// <summary>
    /// Indicates if there is an outstanding patient balance
    /// </summary>
    public bool HasPatientBalance => PatAR != 0;
}
