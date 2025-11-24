using ClaimsMLFramework.Domain;
using ClaimsMLFramework.Infrastructure;
using Microsoft.Extensions.Logging;

namespace ClaimsMLFramework.Application.Services;

/// <summary>
/// Service for pricing orders using ML predictions
/// </summary>
public class OrderPricingService
{
    private readonly ILogger<OrderPricingService> _logger;
    private readonly MLModelService _mlModelService;
    
    public OrderPricingService(
        ILogger<OrderPricingService> logger,
        MLModelService mlModelService)
    {
        _logger = logger;
        _mlModelService = mlModelService;
    }
    
    /// <summary>
    /// Get ML-based pricing prediction for an order
    /// </summary>
    public async Task<Result<OrderPricingResult>> GetOrderPricingAsync(
        OrderPricingRequest request,
        PatientInfo patientInfo,
        EligibilityInfo eligibilityInfo,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation(
                "Pricing order for Patient {PatientId}, Eligibility {EligibilityId}, OrderType {OrderType}",
                request.PatientInternalId,
                request.PreliminaryEligibilityInternalId,
                request.OrderType);
            
            // Use procedure codes from browser extension if provided, otherwise determine from order details
            List<string> procedureCodes;
            List<ProcedureCodeItem>? procedureCodeDetails = null;
            
            if (request.ProcedureCodes != null && request.ProcedureCodes.Any())
            {
                _logger.LogInformation("Using {Count} procedure codes from browser extension: {Codes}", 
                    request.ProcedureCodes.Count, 
                    string.Join(", ", request.ProcedureCodes.Select(pc => pc.Code)));
                
                // Keep ALL procedure codes, including duplicates and $0 items
                procedureCodes = request.ProcedureCodes.Select(pc => pc.Code).ToList();
                procedureCodeDetails = request.ProcedureCodes;
            }
            else
            {
                _logger.LogInformation("Determining procedure codes from order details");
                procedureCodes = DetermineProcedureCodes(request);
            }
            
            if (!procedureCodes.Any())
            {
                return Result<OrderPricingResult>.Failure("Unable to determine procedure codes for order");
            }
            
            // Get pricing for each procedure code
            var predictions = new List<TestPredictionResult>();
            
            foreach (var procedureCode in procedureCodes)
            {
                var predictionRequest = new TestPredictionRequest
                {
                    CarrierName = eligibilityInfo.CarrierName,
                    PlanName = eligibilityInfo.PlanName,
                    ProcedureCode = procedureCode,
                    ServiceYear = request.OrderDate.Year,
                    PatientAge = patientInfo.Age,
                    PatientSex = patientInfo.Sex,
                    ServiceDayOfWeek = (int)request.OrderDate.DayOfWeek + 1,
                    ServiceMonth = request.OrderDate.Month,
                    HasAdjustment = 0,
                    // Use historical statistics from carrier/plan
                    AvgFinalInsPayment = eligibilityInfo.AvgInsPayment,
                    AvgFinalPatPayment = eligibilityInfo.AvgPatPayment,
                    AvgPaymentRate = eligibilityInfo.AvgPaymentRate,
                    StdDevInsPayment = eligibilityInfo.StdDevInsPayment,
                    OutstandingRate = eligibilityInfo.OutstandingRate
                };
                
                var predictionResult = await _mlModelService.TestPredictionAsync(predictionRequest);
                
                if (predictionResult.IsSuccess)
                {
                    predictions.Add(predictionResult.Data!);
                }
                else
                {
                    _logger.LogWarning(
                        "Failed to get prediction for procedure {ProcCode}: {Error}",
                        procedureCode,
                        predictionResult.ErrorMessage);
                }
            }
            
            if (!predictions.Any())
            {
                return Result<OrderPricingResult>.Failure("No predictions available for any procedure codes");
            }
            
            // Build line items for each procedure
            var lineItems = new List<ProcedureLineItem>();
            
            _logger.LogInformation("Building {Count} line items from {PredCount} predictions", 
                procedureCodes.Count, predictions.Count);
            
            for (int i = 0; i < procedureCodes.Count; i++)
            {
                if (i < predictions.Count)
                {
                    var pred = predictions[i];
                    
                    // Get description and retail from browser extension if available
                    string description = GetProcedureDescription(procedureCodes[i]);
                    decimal? retailPrice = null;
                    
                    if (procedureCodeDetails != null && i < procedureCodeDetails.Count)
                    {
                        var procCodeItem = procedureCodeDetails[i];
                        if (!string.IsNullOrWhiteSpace(procCodeItem.Description))
                        {
                            description = procCodeItem.Description;
                        }
                        // Include retail price even if $0.00
                        retailPrice = procCodeItem.RetailPrice;
                    }
                    
                    _logger.LogInformation("Line item {Index}: {Code} - {Desc} (Retail: {Retail})", 
                        i, procedureCodes[i], description, retailPrice);
                    
                    lineItems.Add(new ProcedureLineItem
                    {
                        ProcedureCode = procedureCodes[i],
                        Description = description,
                        InsurancePayment = pred.PredictedInsPayment,
                        PatientPayment = pred.PredictedPatPayment,
                        TotalPayment = pred.PredictedInsPayment + pred.PredictedPatPayment,
                        Confidence = pred.Confidence,
                        RetailPrice = retailPrice
                    });
                }
                else
                {
                    _logger.LogWarning("No prediction available for procedure code {Code} at index {Index}", 
                        procedureCodes[i], i);
                }
            }
            
            // Aggregate predictions
            var result = new OrderPricingResult
            {
                EstimatedInsurancePayment = predictions.Sum(p => p.PredictedInsPayment),
                EstimatedPatientPayment = predictions.Sum(p => p.PredictedPatPayment),
                Confidence = predictions.Average(p => p.Confidence),
                ProcedureCodesUsed = procedureCodes,
                LineItems = lineItems,
                CarrierName = eligibilityInfo.CarrierName,
                PlanName = eligibilityInfo.PlanName,
                ModelUsed = predictions.First().ModelUsed,
                PricingNotes = BuildPricingNotes(request, predictions.Count)
            };
            
            result.EstimatedTotalPayment = result.EstimatedInsurancePayment + result.EstimatedPatientPayment;
            
            _logger.LogInformation(
                "Order pricing complete: Ins=${Ins:N2}, Pat=${Pat:N2}, Total=${Total:N2}, Confidence={Conf:P0}",
                result.EstimatedInsurancePayment,
                result.EstimatedPatientPayment,
                result.EstimatedTotalPayment,
                result.Confidence);
            
            return Result<OrderPricingResult>.Success(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to price order");
            return Result<OrderPricingResult>.Failure(ex.Message);
        }
    }
    
    /// <summary>
    /// Determine procedure codes based on order type and details
    /// </summary>
    private List<string> DetermineProcedureCodes(OrderPricingRequest request)
    {
        var codes = new List<string>();
        
        switch (request.OrderType.ToUpper())
        {
            case "E": // Eyeglass
                if (request.EyeglassDetail != null)
                {
                    // Frame procedures
                    if (request.EyeglassDetail.EyeglassOrderType == 1 || // Complete
                        request.EyeglassDetail.EyeglassOrderType == 2)   // Frame Only
                    {
                        codes.Add("V2020"); // Single Vision Frame
                    }
                    
                    // Lens procedures
                    if (request.EyeglassDetail.EyeglassOrderType == 1 || // Complete
                        request.EyeglassDetail.EyeglassOrderType == 3)   // Lens Only
                    {
                        if (request.EyeglassDetail.HasProgressiveLens)
                        {
                            codes.Add("V2781"); // Progressive lens
                        }
                        else
                        {
                            codes.Add("V2100"); // Single vision sphere lens
                        }
                        
                        // Coatings and options
                        if (request.EyeglassDetail.HasAntiReflectiveCoating)
                        {
                            codes.Add("V2750"); // Anti-reflective coating
                        }
                        
                        if (request.EyeglassDetail.HasPolycarbonate)
                        {
                            codes.Add("V2784"); // Polycarbonate lens
                        }
                    }
                }
                break;
                
            case "C": // Contact Lens
                if (request.ContactLensDetail != null)
                {
                    codes.Add("V2500"); // Contact lens fitting
                    codes.Add("V2531"); // Contact lens supply
                }
                break;
                
            case "M": // Medical/Exam
                if (request.ExamDetail != null)
                {
                    if (request.ExamDetail.IsNewPatient)
                    {
                        codes.Add("92004"); // Comprehensive eye exam, new patient
                    }
                    else
                    {
                        codes.Add("92014"); // Comprehensive eye exam, established patient
                    }
                    
                    if (request.ExamDetail.HasDilation)
                    {
                        codes.Add("92018"); // Ophthalmological examination and evaluation
                    }
                }
                else
                {
                    // Default exam code
                    codes.Add("92014");
                }
                break;
                
            default:
                _logger.LogWarning("Unknown order type: {OrderType}", request.OrderType);
                break;
        }
        
        return codes;
    }
    
    /// <summary>
    /// Get human-readable description for procedure code
    /// </summary>
    private string GetProcedureDescription(string procedureCode)
    {
        return procedureCode switch
        {
            "V2020" => "Frames",
            "V2100" => "Single Vision Lenses - Spherical",
            "V2200" => "Bifocal Lenses",
            "V2300" => "Trifocal Lenses",
            "V2781" => "Progressive Lenses",
            "V2750" => "Anti-Reflective Coating",
            "V2784" => "Polycarbonate Lenses",
            "V2755" => "Photochromic Lenses",
            "V2500" => "Contact Lens Fitting",
            "V2530" => "Contact Lenses (Conventional)",
            "V2531" => "Contact Lenses (Disposable)",
            "92004" => "Comprehensive Eye Exam",
            "92012" => "Routine Eye Exam",
            "92014" => "Follow-up Eye Exam",
            _ => $"Procedure {procedureCode}"
        };
    }
    
    /// <summary>
    /// Build pricing notes explaining the prediction
    /// </summary>
    private string BuildPricingNotes(OrderPricingRequest request, int procedureCount)
    {
        var notes = $"ML prediction based on {procedureCount} procedure code(s) for {request.OrderType} order. ";
        
        if (request.OrderType == "E" && request.EyeglassDetail != null)
        {
            var features = new List<string>();
            if (request.EyeglassDetail.HasProgressiveLens) features.Add("progressive");
            if (request.EyeglassDetail.HasAntiReflectiveCoating) features.Add("AR coating");
            if (request.EyeglassDetail.HasPolycarbonate) features.Add("polycarbonate");
            
            if (features.Any())
            {
                notes += $"Features: {string.Join(", ", features)}. ";
            }
        }
        
        notes += "Pricing based on historical carrier/plan payment patterns.";
        
        return notes;
    }
}

/// <summary>
/// Patient information for pricing
/// </summary>
public class PatientInfo
{
    public int PatientInternalId { get; set; }
    public int Age { get; set; }
    public string Sex { get; set; } = "U";
}

/// <summary>
/// Eligibility/insurance information for pricing
/// </summary>
public class EligibilityInfo
{
    public int EligibilityInternalId { get; set; }
    public string CarrierName { get; set; } = string.Empty;
    public string PlanName { get; set; } = string.Empty;
    
    // Historical payment statistics for this carrier/plan
    public double AvgInsPayment { get; set; } = 100.0;
    public double AvgPatPayment { get; set; } = 20.0;
    public double AvgPaymentRate { get; set; } = 0.85;
    public double StdDevInsPayment { get; set; } = 15.0;
    public double OutstandingRate { get; set; } = 0.05;
}
