using ClaimsMLFramework.Application.Services;
using ClaimsMLFramework.Domain;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsMLDashboard.Controllers;

[ApiController]
[Route("api/[controller]")]
[EnableCors("AllowAll")]
public class PricingController : ControllerBase
{
    private readonly ILogger<PricingController> _logger;
    private readonly OrderPricingService _pricingService;
    
    public PricingController(
        ILogger<PricingController> logger,
        OrderPricingService pricingService)
    {
        _logger = logger;
        _pricingService = pricingService;
    }
    
    /// <summary>
    /// Get ML-based pricing prediction for an order
    /// </summary>
    [HttpPost("predict")]
    public async Task<ActionResult<OrderPricingResult>> PredictPricing([FromBody] BrowserOrderRequest request)
    {
        try
        {
            _logger.LogInformation("Pricing request received for Patient {PatientId}", request.PatientInternalId);
            
            // Map browser request to order pricing request
            var orderRequest = new OrderPricingRequest
            {
                OfficeExternalId = request.OfficeExternalId,
                PatientInternalId = request.PatientInternalId,
                ProviderEmployeeInternalId = request.ProviderEmployeeInternalId,
                PreliminaryEligibilityInternalId = request.PreliminaryEligibilityInternalId,
                OrderType = request.OrderType,
                OrderDate = request.OrderDate,
                ProcedureCodes = request.Items?.Select(item => new ProcedureCodeItem
                {
                    Code = item.ProcedureCode,
                    Description = item.Description,
                    RetailPrice = item.RetailPrice
                }).ToList(),
                EyeglassDetail = request.EyeglassDetail,
                ContactLensDetail = request.ContactLensDetail,
                ExamDetail = request.ExamDetail
            };
            
            // Get patient info (in production, fetch from database)
            var patientInfo = await GetPatientInfoAsync(request.PatientInternalId);
            
            // Get eligibility info - use carrier/plan from request if provided
            var eligibilityInfo = await GetEligibilityInfoAsync(
                request.PreliminaryEligibilityInternalId, 
                request.CarrierName, 
                request.PlanName);
            
            // Get ML pricing
            var result = await _pricingService.GetOrderPricingAsync(orderRequest, patientInfo, eligibilityInfo);
            
            if (!result.IsSuccess)
            {
                _logger.LogError("Pricing failed: {Error}", result.ErrorMessage);
                return BadRequest(new { error = result.ErrorMessage });
            }
            
            return Ok(result.Data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Pricing request failed");
            return StatusCode(500, new { error = "Internal server error", details = ex.Message });
        }
    }
    
    /// <summary>
    /// Get patient information
    /// TODO: Replace with actual database lookup
    /// </summary>
    private async Task<PatientInfo> GetPatientInfoAsync(int patientId)
    {
        await Task.CompletedTask;
        
        // Mock patient data - replace with database call
        return new PatientInfo
        {
            PatientInternalId = patientId,
            Age = 45, // TODO: Calculate from DOB
            Sex = "U" // TODO: Fetch from database
        };
    }
    
    /// <summary>
    /// Get eligibility information
    /// TODO: Replace with actual database lookup
    /// </summary>
    private async Task<EligibilityInfo> GetEligibilityInfoAsync(
        int eligibilityId, 
        string? carrierNameFromRequest = null, 
        string? planNameFromRequest = null)
    {
        await Task.CompletedTask;
        
        // Use carrier/plan from request if provided (extracted from Eyefinity page)
        // If not provided, leave blank (don't default to VSP)
        var carrierName = !string.IsNullOrWhiteSpace(carrierNameFromRequest) 
            ? carrierNameFromRequest 
            : string.Empty;  // No default - use what's provided
        
        var planName = !string.IsNullOrWhiteSpace(planNameFromRequest) 
            ? planNameFromRequest 
            : string.Empty;  // No default - use what's provided
        
        _logger.LogInformation(
            "Using CarrierName: {Carrier}, PlanName: {Plan} (from request: {FromRequest})",
            carrierName,
            planName,
            carrierNameFromRequest != null && planNameFromRequest != null);
        
        // Mock eligibility data - replace with database call
        // In production, fetch historical statistics from database
        return new EligibilityInfo
        {
            EligibilityInternalId = eligibilityId,
            CarrierName = carrierName,
            PlanName = planName,
            // Historical statistics (from carrier_plan_stats.csv or database)
            AvgInsPayment = 124.50,
            AvgPatPayment = 22.30,
            AvgPaymentRate = 0.85,
            StdDevInsPayment = 18.40,
            OutstandingRate = 0.05
        };
    }
}

/// <summary>
/// Request model from browser extension
/// </summary>
public class BrowserOrderRequest
{
    public string OfficeExternalId { get; set; } = string.Empty;
    public int PatientInternalId { get; set; }
    public int ProviderEmployeeInternalId { get; set; }
    public int PreliminaryEligibilityInternalId { get; set; }
    public string OrderType { get; set; } = string.Empty;
    public DateTime OrderDate { get; set; }
    public string? CarrierName { get; set; }  // From page extraction
    public string? PlanName { get; set; }      // From page extraction
    public List<OrderItem>? Items { get; set; }  // Procedure codes from browser extension
    public EyeglassOrderDetail? EyeglassDetail { get; set; }
    public ContactLensOrderDetail? ContactLensDetail { get; set; }
    public ExamOrderDetail? ExamDetail { get; set; }
}

/// <summary>
/// Individual order item with procedure code from browser extension
/// </summary>
 public class OrderItem
{
    public string ProcedureCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal RetailPrice { get; set; }
    public string? ServiceDescription { get; set; }
}
