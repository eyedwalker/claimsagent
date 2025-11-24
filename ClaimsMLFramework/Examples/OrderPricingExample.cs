using ClaimsMLFramework.Application.Services;
using ClaimsMLFramework.Domain;
using Microsoft.Extensions.Logging;

namespace ClaimsMLFramework.Examples;

/// <summary>
/// Example: Using ML predictions to price orders
/// </summary>
public class OrderPricingExample
{
    private readonly OrderPricingService _pricingService;
    private readonly ILogger<OrderPricingExample> _logger;
    
    public OrderPricingExample(
        OrderPricingService pricingService,
        ILogger<OrderPricingExample> logger)
    {
        _pricingService = pricingService;
        _logger = logger;
    }
    
    /// <summary>
    /// Example: Price an eyeglass order
    /// </summary>
    public async Task<OrderPricingResult?> PriceEyeglassOrderAsync()
    {
        // Your order data
        var orderRequest = new OrderPricingRequest
        {
            OfficeExternalId = "936",
            PatientInternalId = 7190114,
            ProviderEmployeeInternalId = 116960,
            PreliminaryEligibilityInternalId = 8348723,
            OrderType = "E", // Eyeglass
            OrderDate = DateTime.Parse("2025-11-23T00:11:17.906Z"),
            EyeglassDetail = new EyeglassOrderDetail
            {
                EyeglassOrderType = 1, // Complete pair
                HasProgressiveLens = true,
                HasAntiReflectiveCoating = true,
                HasPolycarbonate = true,
                FrameRetail = 150.00m,
                LensRetail = 200.00m
            }
        };
        
        // Patient information (would come from your database)
        var patientInfo = new PatientInfo
        {
            PatientInternalId = 7190114,
            Age = 45,
            Sex = "F"
        };
        
        // Eligibility/insurance information (would come from your database)
        var eligibilityInfo = new EligibilityInfo
        {
            EligibilityInternalId = 8348723,
            CarrierName = "VSP",
            PlanName = "VSP CHOICE",
            // Historical statistics for VSP CHOICE plan (from carrier_plan_stats.csv)
            AvgInsPayment = 124.50,
            AvgPatPayment = 22.30,
            AvgPaymentRate = 0.85,
            StdDevInsPayment = 18.40,
            OutstandingRate = 0.05
        };
        
        // Get ML-based pricing
        var result = await _pricingService.GetOrderPricingAsync(
            orderRequest,
            patientInfo,
            eligibilityInfo);
        
        if (result.IsSuccess)
        {
            var pricing = result.Data!;
            
            _logger.LogInformation(@"
╔══════════════════════════════════════════════════════════════╗
║                    ORDER PRICING ESTIMATE                     ║
╠══════════════════════════════════════════════════════════════╣
║ Order Type:           Eyeglass (Complete Pair)                ║
║ Patient:              #{PatientId}                            ║
║ Carrier:              {Carrier}                               ║
║ Plan:                 {Plan}                                  ║
╠══════════════════════════════════════════════════════════════╣
║ ESTIMATED PAYMENTS:                                           ║
║   Insurance Payment:  ${InsPayment,-10:N2}                   ║
║   Patient Payment:    ${PatPayment,-10:N2}                   ║
║   Total Expected:     ${Total,-10:N2}                        ║
╠══════════════════════════════════════════════════════════════╣
║ Confidence:           {Confidence:P0}                         ║
║ Model:                {Model}                                 ║
║ Procedure Codes:      {ProcCodes}                            ║
╠══════════════════════════════════════════════════════════════╣
║ Notes: {Notes}                                                ║
╚══════════════════════════════════════════════════════════════╝",
                patientInfo.PatientInternalId,
                pricing.CarrierName,
                pricing.PlanName,
                pricing.EstimatedInsurancePayment,
                pricing.EstimatedPatientPayment,
                pricing.EstimatedTotalPayment,
                pricing.Confidence,
                pricing.ModelUsed,
                string.Join(", ", pricing.ProcedureCodesUsed),
                pricing.PricingNotes);
            
            return pricing;
        }
        else
        {
            _logger.LogError("Failed to price order: {Error}", result.ErrorMessage);
            return null;
        }
    }
    
    /// <summary>
    /// Example: Price a contact lens order
    /// </summary>
    public async Task<OrderPricingResult?> PriceContactLensOrderAsync()
    {
        var orderRequest = new OrderPricingRequest
        {
            OfficeExternalId = "936",
            PatientInternalId = 7190115,
            ProviderEmployeeInternalId = 116960,
            PreliminaryEligibilityInternalId = 8348724,
            OrderType = "C", // Contact Lens
            OrderDate = DateTime.Now,
            ContactLensDetail = new ContactLensOrderDetail
            {
                ContactLensType = "Daily Disposable",
                QuantityOrdered = 90,
                RetailPrice = 180.00m
            }
        };
        
        var patientInfo = new PatientInfo
        {
            PatientInternalId = 7190115,
            Age = 28,
            Sex = "M"
        };
        
        var eligibilityInfo = new EligibilityInfo
        {
            EligibilityInternalId = 8348724,
            CarrierName = "VSP",
            PlanName = "VSP SIGNATURE",
            AvgInsPayment = 130.00,
            AvgPatPayment = 25.00,
            AvgPaymentRate = 0.84,
            StdDevInsPayment = 20.00,
            OutstandingRate = 0.06
        };
        
        var result = await _pricingService.GetOrderPricingAsync(
            orderRequest,
            patientInfo,
            eligibilityInfo);
        
        if (result.IsSuccess)
        {
            _logger.LogInformation(
                "Contact Lens Order Pricing: Ins=${Ins:N2}, Pat=${Pat:N2}, Total=${Total:N2}",
                result.Data!.EstimatedInsurancePayment,
                result.Data!.EstimatedPatientPayment,
                result.Data!.EstimatedTotalPayment);
            
            return result.Data;
        }
        
        return null;
    }
    
    /// <summary>
    /// Example: Price an exam order
    /// </summary>
    public async Task<OrderPricingResult?> PriceExamOrderAsync()
    {
        var orderRequest = new OrderPricingRequest
        {
            OfficeExternalId = "936",
            PatientInternalId = 7190116,
            ProviderEmployeeInternalId = 116960,
            PreliminaryEligibilityInternalId = 8348725,
            OrderType = "M", // Medical/Exam
            OrderDate = DateTime.Now,
            ExamDetail = new ExamOrderDetail
            {
                ExamType = "Comprehensive",
                IsNewPatient = false,
                HasDilation = true
            }
        };
        
        var patientInfo = new PatientInfo
        {
            PatientInternalId = 7190116,
            Age = 62,
            Sex = "F"
        };
        
        var eligibilityInfo = new EligibilityInfo
        {
            EligibilityInternalId = 8348725,
            CarrierName = "EYEMED",
            PlanName = "EYEMED MANUAL PLAN",
            AvgInsPayment = 95.00,
            AvgPatPayment = 15.00,
            AvgPaymentRate = 0.86,
            StdDevInsPayment = 12.00,
            OutstandingRate = 0.04
        };
        
        var result = await _pricingService.GetOrderPricingAsync(
            orderRequest,
            patientInfo,
            eligibilityInfo);
        
        if (result.IsSuccess)
        {
            _logger.LogInformation(
                "Exam Order Pricing: Ins=${Ins:N2}, Pat=${Pat:N2}, Total=${Total:N2}",
                result.Data!.EstimatedInsurancePayment,
                result.Data!.EstimatedPatientPayment,
                result.Data!.EstimatedTotalPayment);
            
            return result.Data;
        }
        
        return null;
    }
    
    /// <summary>
    /// Example: Batch pricing for multiple orders
    /// </summary>
    public async Task BatchPriceOrdersAsync(List<OrderPricingRequest> orders)
    {
        _logger.LogInformation("Batch pricing {Count} orders...", orders.Count);
        
        var results = new List<OrderPricingResult>();
        
        foreach (var order in orders)
        {
            // In real implementation, fetch patient and eligibility from database
            var patientInfo = await FetchPatientInfoAsync(order.PatientInternalId);
            var eligibilityInfo = await FetchEligibilityInfoAsync(order.PreliminaryEligibilityInternalId);
            
            var result = await _pricingService.GetOrderPricingAsync(order, patientInfo, eligibilityInfo);
            
            if (result.IsSuccess)
            {
                results.Add(result.Data!);
            }
        }
        
        // Summary
        _logger.LogInformation(@"
Batch Pricing Complete:
  Orders Priced:        {Count}
  Total Insurance:      ${TotalIns:N2}
  Total Patient:        ${TotalPat:N2}
  Grand Total:          ${GrandTotal:N2}
  Avg Confidence:       {AvgConf:P0}",
            results.Count,
            results.Sum(r => r.EstimatedInsurancePayment),
            results.Sum(r => r.EstimatedPatientPayment),
            results.Sum(r => r.EstimatedTotalPayment),
            results.Average(r => r.Confidence));
    }
    
    // Placeholder methods - implement with your database access
    private async Task<PatientInfo> FetchPatientInfoAsync(int patientId)
    {
        // TODO: Fetch from your database
        await Task.CompletedTask;
        return new PatientInfo { PatientInternalId = patientId, Age = 45, Sex = "U" };
    }
    
    private async Task<EligibilityInfo> FetchEligibilityInfoAsync(int eligibilityId)
    {
        // TODO: Fetch from your database
        await Task.CompletedTask;
        return new EligibilityInfo 
        { 
            EligibilityInternalId = eligibilityId,
            CarrierName = "VSP",
            PlanName = "VSP CHOICE",
            AvgInsPayment = 100.0,
            AvgPatPayment = 20.0,
            AvgPaymentRate = 0.85,
            StdDevInsPayment = 15.0,
            OutstandingRate = 0.05
        };
    }
}
