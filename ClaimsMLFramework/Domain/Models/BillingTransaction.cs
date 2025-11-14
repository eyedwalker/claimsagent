namespace ClaimsMLFramework.Domain.Models;

/// <summary>
/// Represents financial transactions from BillingTransaction table
/// This is the KEY table for actual payment/AR tracking
/// </summary>
public class BillingTransaction
{
    public int TransId { get; set; }
    public int LineItemId { get; set; }
    public int? OrderId { get; set; }
    public DateTime TransactionDate { get; set; }
    public int TransTypeId { get; set; }
    
    // Accounts Receivable tracking
    public decimal? InsAR { get; set; }
    public decimal? PatAR { get; set; }
    public decimal? InsDeltaAR { get; set; }
    public decimal? PatDeltaAR { get; set; }
    
    // Transaction validity
    public bool IsVoid { get; set; }
    public int? AdjustmentReasonID { get; set; }
    
    // Related data (from joins)
    public string? TransactionTypeDescription { get; set; }
    public string? OfficeNum { get; set; }
    public string? ItemDescription { get; set; }
    public string? ItemType { get; set; }
}
