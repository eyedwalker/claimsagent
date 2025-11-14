namespace ClaimsMLFramework.Domain.Models;

/// <summary>
/// Represents comprehensive claim information from BillingClaim and BillingClaimData tables
/// Based on Eyefinity.Access.Claim.Interface.Models.BillingClaimData
/// </summary>
public class ClaimInfo
{
    // === Core Claim Identifiers ===
    public int ClaimDataId { get; set; }
    public int ClaimId { get; set; }
    
    // === From BillingClaim ===
    public string? TransNum { get; set; }
    public int? OrderInsuranceId { get; set; }
    public int? InsType { get; set; }
    public DateTime ServiceDate { get; set; }
    public DateTime ClaimDate { get; set; }
    public DateTime? BillingDate { get; set; }
    public int? BillingModeID { get; set; }
    public string? PrimaryFlag { get; set; }
    
    // === Office & Location ===
    public string? OfficeNum { get; set; }
    public string? PlaceOfService { get; set; }
    public string? OfficeLocation { get; set; }
    public int? Location { get; set; }
    
    // === Authorization ===
    public string? AuthorizationNo { get; set; }
    public string? AuthorizationQualifier { get; set; }
    
    // === Carrier Information ===
    public string? CarrierId { get; set; }
    public string? CarrierName { get; set; }
    public string? CarrierAddress1 { get; set; }
    public string? CarrierAddress2 { get; set; }
    public string? CarrierCity { get; set; }
    public string? CarrierState { get; set; }
    public string? CarrierZip { get; set; }
    public string? CarrierReceivableId { get; set; }
    public string? CarrierPayableId { get; set; }
    
    // === Insurance Plan ===
    public int? PlanId { get; set; }
    public string? PlanName { get; set; }
    
    // === Insured Information ===
    public string? InsuredId { get; set; }
    public string? InsuredSsn { get; set; }
    public string? InsuredFirstName { get; set; }
    public string? InsuredMiddle { get; set; }
    public string? InsuredLastName { get; set; }
    public DateTime? InsuredDob { get; set; }
    public string? InsuredSex { get; set; }
    public string? InsuredAddress { get; set; }
    public string? InsuredCity { get; set; }
    public string? InsuredState { get; set; }
    public string? InsuredZip { get; set; }
    public string? InsuredPhone { get; set; }
    public string? InsuredPolicyGroup { get; set; }
    
    // === Patient Information ===
    public int? PatientRelationshipId { get; set; }
    public string? PatientFirstName { get; set; }
    public string? PatientMiddle { get; set; }
    public string? PatientLastName { get; set; }
    public DateTime? PatientDob { get; set; }
    public string? PatientSex { get; set; }
    public string? PatientAddress { get; set; }
    public string? PatientCity { get; set; }
    public string? PatientState { get; set; }
    public string? PatientZip { get; set; }
    public string? PatientPhone { get; set; }
    public int? PatientMaritalStatus { get; set; }
    
    // === Provider Information ===
    // Rendering Provider
    public string? RenderingProviderId { get; set; }
    public string? RenderingProviderFirstName { get; set; }
    public string? RenderingProviderLastName { get; set; }
    public string? RenderingProviderNpi { get; set; }
    
    // Referring Provider
    public string? ReferringProviderId { get; set; }
    public string? ReferringProviderFirstName { get; set; }
    public string? ReferringProviderLastName { get; set; }
    public string? ReferringProviderNpi { get; set; }
    public string? ReferringProviderQualifier { get; set; }
    
    // Billing Provider
    public string? BillingProviderName { get; set; }
    public string? BillingProviderFirstName { get; set; }
    public string? BillingProviderAddress1 { get; set; }
    public string? BillingProviderAddress2 { get; set; }
    public string? BillingProviderCity { get; set; }
    public string? BillingProviderState { get; set; }
    public string? BillingProviderZipCode { get; set; }
    public string? BillingProviderNpi { get; set; }
    public string? BillingProviderNpiQualifier { get; set; }
    public string? BillingProviderTaxId { get; set; }
    public string? BillingProviderNumber { get; set; }
    public string? BillingProviderOtherIdQualifier { get; set; }
    public string? BillingProviderOtherId { get; set; }
    public string? BillingProviderTaxonomyCode { get; set; }
    
    // === Service Location ===
    public string? ServiceLocationName { get; set; }
    public string? ServiceAddress { get; set; }
    public string? ServiceCity { get; set; }
    public string? ServiceState { get; set; }
    public string? ServiceZip { get; set; }
    public string? FacilityQualifier { get; set; }
    public string? FacilityId { get; set; }
    
    // === Diagnosis Codes (ICD-10) ===
    public string? DiagCode1 { get; set; }
    public string? DiagCode2 { get; set; }
    public string? DiagCode3 { get; set; }
    public string? DiagCode4 { get; set; }
    public string? DiagCode5 { get; set; }
    public string? DiagCode6 { get; set; }
    public string? DiagCode7 { get; set; }
    public string? DiagCode8 { get; set; }
    public string? DiagCode9 { get; set; }
    public string? DiagCode10 { get; set; }
    public string? DiagCode11 { get; set; }
    public string? DiagCode12 { get; set; }
    public string? IcdRevisionIndicator { get; set; }
    
    // === Surgery Information ===
    public DateTime? SurgeryDate { get; set; }
    public string? SurgeryEye { get; set; }
    
    // === Accident/Employment ===
    public DateTime? AccidentDate { get; set; }
    public string? AutoAccident { get; set; }
    public string? AutoAccidentState { get; set; }
    public string? OtherAccident { get; set; }
    public string? Employment { get; set; }
    
    // === Hospitalization ===
    public DateTime? HospitalizationFromDate { get; set; }
    public DateTime? HospitalizationToDate { get; set; }
    public DateTime? AssumedCareDate { get; set; }
    public DateTime? RelinquishedCareDate { get; set; }
    
    // === Other Insured ===
    public string? OtherInsuredCarrier { get; set; }
    public string? OtherInsuredFirstName { get; set; }
    public string? OtherInsuredLastName { get; set; }
    public string? OtherInsuredPlanName { get; set; }
    public DateTime? OtherInsuredDob { get; set; }
    public string? OtherInsuredSex { get; set; }
    public int? OtherInsuredRelationShipId { get; set; }
    public string? OtherInsuredSubscriberId { get; set; }
    
    // === Resubmission ===
    public int? ResubmissionCode { get; set; }
    public string? OriginalRefNum { get; set; }
    
    // === EDI 837 Electronic Filing ===
    public string? Edi837ReportTypeCode { get; set; }
    public string? Edi837ReportTransmissionCode { get; set; }
    public string? AttachmentControlNumber { get; set; }
    
    // === HCFA Form Fields ===
    public string? Hcfa32 { get; set; }
    public string? Hcfa33 { get; set; }
    
    // === VSP Coordination of Benefits ===
    public string? VspCobSecondaryInsAuthNo { get; set; }
    
    // === Financial ===
    public decimal? AmountPaid { get; set; }
    
    // === Additional Info ===
    public string? AdditionalInfo { get; set; }
    public string? GroupName { get; set; }
    public int? GroupHealth { get; set; }
    
    // === Medicare ===
    public bool IsMedicareDmerc { get; set; }
    
    // === Metadata ===
    public DateTime? SignatureDate { get; set; }
    public DateTime ModifiedDate { get; set; }
    public int UserId { get; set; }
    
    /// <summary>
    /// CRITICAL: Indicates whether this is the current version of the claim data.
    /// Always filter WHERE IsCurrent = 1 in queries!
    /// </summary>
    public bool IsCurrent { get; set; }
    
    // === Aggregated Financial (from BillingClaimLineItem) ===
    public decimal? TotalChargeAmount { get; set; }
    public decimal? TotalAllowance { get; set; }
    public decimal? TotalCopay { get; set; }
    public decimal? TotalInsuranceDiscount { get; set; }
}
