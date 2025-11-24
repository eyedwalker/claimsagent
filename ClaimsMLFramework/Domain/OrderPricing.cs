namespace ClaimsMLFramework.Domain;

/// <summary>
/// Order pricing request
/// </summary>
public class OrderPricingRequest
{
    public string OfficeExternalId { get; set; } = string.Empty;
    public int PatientInternalId { get; set; }
    public int ProviderEmployeeInternalId { get; set; }
    public int PreliminaryEligibilityInternalId { get; set; }
    public string OrderType { get; set; } = string.Empty; // E=Eyeglass, C=Contact, M=Medical
    public DateTime OrderDate { get; set; }
    public List<ProcedureCodeItem>? ProcedureCodes { get; set; } // From browser extension (optional)
    public EyeglassOrderDetail? EyeglassDetail { get; set; }
    public ContactLensOrderDetail? ContactLensDetail { get; set; }
    public ExamOrderDetail? ExamDetail { get; set; }
}

/// <summary>
/// Procedure code with retail price from Eyefinity
/// </summary>
public class ProcedureCodeItem
{
    public string Code { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal RetailPrice { get; set; }
}

/// <summary>
/// Eyeglass order details
/// </summary>
public class EyeglassOrderDetail
{
    public int EyeglassOrderType { get; set; } // 1=Complete, 2=Frame Only, 3=Lens Only
    public bool HasProgressiveLens { get; set; }
    public bool HasPhotochromicLens { get; set; }
    public bool HasAntiReflectiveCoating { get; set; }
    public bool HasPolycarbonate { get; set; }
    public decimal? FrameRetail { get; set; }
    public decimal? LensRetail { get; set; }
}

/// <summary>
/// Contact lens order details
/// </summary>
public class ContactLensOrderDetail
{
    public string? ContactLensType { get; set; }
    public int? QuantityOrdered { get; set; }
    public decimal? RetailPrice { get; set; }
}

/// <summary>
/// Exam order details
/// </summary>
public class ExamOrderDetail
{
    public string? ExamType { get; set; } // Comprehensive, Routine, etc.
    public bool IsNewPatient { get; set; }
    public bool HasDilation { get; set; }
}

/// <summary>
/// Order pricing result with ML predictions
/// </summary>
public class OrderPricingResult
{
    public decimal EstimatedInsurancePayment { get; set; }
    public decimal EstimatedPatientPayment { get; set; }
    public decimal EstimatedTotalPayment { get; set; }
    public decimal Confidence { get; set; }
    public List<string> ProcedureCodesUsed { get; set; } = new();
    public List<ProcedureLineItem> LineItems { get; set; } = new();
    public string? CarrierName { get; set; }
    public string? PlanName { get; set; }
    public string? ModelUsed { get; set; }
    public string? PricingNotes { get; set; }
}

/// <summary>
/// Individual procedure line item with pricing breakdown
/// </summary>
public class ProcedureLineItem
{
    public string ProcedureCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal InsurancePayment { get; set; }
    public decimal PatientPayment { get; set; }
    public decimal TotalPayment { get; set; }
    public decimal Confidence { get; set; }
    public decimal? RetailPrice { get; set; }  // From Eyefinity (optional)
}
