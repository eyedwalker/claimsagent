# Order Pricing Integration Guide

## Overview

This guide shows how to use ML predictions to price orders in real-time based on your order data.

## Architecture

```
Your Order Data → OrderPricingService → ML Prediction Service → Pricing Estimate
```

## Quick Start

### 1. Register the Service

```csharp
// In your Program.cs or Startup.cs
services.AddScoped<OrderPricingService>();
services.AddScoped<MLModelService>();
```

### 2. Use in Your Order Controller/Service

```csharp
public class YourOrderService
{
    private readonly OrderPricingService _pricingService;
    
    public async Task<OrderPricingResult> PriceOrder(YourOrderModel order)
    {
        // Map your order data to OrderPricingRequest
        var pricingRequest = new OrderPricingRequest
        {
            OfficeExternalId = order.OfficeExternalId,
            PatientInternalId = order.PatientInternalId,
            ProviderEmployeeInternalId = order.ProviderEmployeeInternalId,
            PreliminaryEligibilityInternalId = order.PreliminaryEligibilityInternalId,
            OrderType = order.OrderType, // "E", "C", or "M"
            OrderDate = order.OrderDate,
            EyeglassDetail = MapEyeglassDetail(order.EyeglassDetail)
        };
        
        // Get patient info from your database
        var patientInfo = new PatientInfo
        {
            PatientInternalId = order.PatientInternalId,
            Age = await GetPatientAge(order.PatientInternalId),
            Sex = await GetPatientSex(order.PatientInternalId)
        };
        
        // Get eligibility info from your database
        var eligibilityInfo = new EligibilityInfo
        {
            EligibilityInternalId = order.PreliminaryEligibilityInternalId,
            CarrierName = await GetCarrierName(order.PreliminaryEligibilityInternalId),
            PlanName = await GetPlanName(order.PreliminaryEligibilityInternalId),
            // Use historical stats from carrier_plan_stats.csv or database
            AvgInsPayment = 100.0,
            AvgPatPayment = 20.0,
            AvgPaymentRate = 0.85,
            StdDevInsPayment = 15.0,
            OutstandingRate = 0.05
        };
        
        // Get ML-based pricing
        var result = await _pricingService.GetOrderPricingAsync(
            pricingRequest,
            patientInfo,
            eligibilityInfo);
        
        if (result.IsSuccess)
        {
            return result.Data!;
        }
        else
        {
            throw new Exception($"Pricing failed: {result.ErrorMessage}");
        }
    }
}
```

## Order Types and Procedure Codes

### Eyeglass Orders (`OrderType = "E"`)

**Complete Pair** (`EyeglassOrderType = 1`):
- Frame: `V2020`
- Lens: `V2100` (single vision) or `V2781` (progressive)
- Coatings: `V2750` (AR), `V2784` (polycarbonate)

**Frame Only** (`EyeglassOrderType = 2`):
- Frame: `V2020`

**Lens Only** (`EyeglassOrderType = 3`):
- Lens: `V2100` or `V2781`
- Coatings: `V2750`, `V2784`

### Contact Lens Orders (`OrderType = "C"`)

- Fitting: `V2500`
- Supply: `V2531`

### Exam Orders (`OrderType = "M"`)

- New Patient: `92004`
- Established Patient: `92014`
- With Dilation: `92018`

## Pricing Result

```csharp
public class OrderPricingResult
{
    public decimal EstimatedInsurancePayment { get; set; }  // What insurance will pay
    public decimal EstimatedPatientPayment { get; set; }    // What patient will pay
    public decimal EstimatedTotalPayment { get; set; }      // Total expected
    public decimal Confidence { get; set; }                 // Prediction confidence (0-1)
    public List<string> ProcedureCodesUsed { get; set; }    // Codes used for pricing
    public string CarrierName { get; set; }                 // Insurance carrier
    public string PlanName { get; set; }                    // Insurance plan
    public string ModelUsed { get; set; }                   // ML model used
    public string PricingNotes { get; set; }                // Explanation
}
```

## Example Output

```
╔══════════════════════════════════════════════════════════════╗
║                    ORDER PRICING ESTIMATE                     ║
╠══════════════════════════════════════════════════════════════╣
║ Order Type:           Eyeglass (Complete Pair)                ║
║ Patient:              #7190114                                ║
║ Carrier:              VSP                                     ║
║ Plan:                 VSP CHOICE                              ║
╠══════════════════════════════════════════════════════════════╣
║ ESTIMATED PAYMENTS:                                           ║
║   Insurance Payment:  $368.50                                 ║
║   Patient Payment:    $45.20                                  ║
║   Total Expected:     $413.70                                 ║
╠══════════════════════════════════════════════════════════════╣
║ Confidence:           78%                                     ║
║ Model:                XGBoost                                 ║
║ Procedure Codes:      V2020, V2781, V2750, V2784            ║
╠══════════════════════════════════════════════════════════════╣
║ Notes: ML prediction based on 4 procedure codes for E order. ║
║        Features: progressive, AR coating, polycarbonate.      ║
║        Pricing based on historical carrier/plan patterns.    ║
╚══════════════════════════════════════════════════════════════╝
```

## Integration Points

### 1. Real-Time Pricing (At Order Entry)

Show pricing estimate as user builds the order:

```csharp
// As user selects options, update pricing in real-time
public async Task<ActionResult> GetPricingEstimate([FromBody] OrderPricingRequest request)
{
    var pricing = await _pricingService.GetOrderPricingAsync(request, patientInfo, eligibilityInfo);
    
    return Ok(new {
        insurancePayment = pricing.Data.EstimatedInsurancePayment,
        patientPayment = pricing.Data.EstimatedPatientPayment,
        totalPayment = pricing.Data.EstimatedTotalPayment,
        confidence = pricing.Data.Confidence
    });
}
```

### 2. Batch Pricing (For Existing Orders)

Price multiple orders at once:

```csharp
var orders = await _orderRepository.GetUnpricedOrdersAsync();

foreach (var order in orders)
{
    var pricing = await _pricingService.GetOrderPricingAsync(...);
    await _orderRepository.UpdatePricingAsync(order.Id, pricing.Data);
}
```

### 3. Price Comparison

Compare ML pricing vs actual billed amounts:

```csharp
var mlPricing = await _pricingService.GetOrderPricingAsync(...);
var actualBilled = order.ClaimBilled?.TotalAmount ?? 0;
var variance = actualBilled - mlPricing.Data.EstimatedTotalPayment;
```

## Historical Statistics

The service uses carrier/plan historical statistics for better predictions. You can:

### Option 1: Use CarrierStatsService

```csharp
var stats = await _carrierStatsService.GetCarrierStatsAsync();
var carrierPlan = stats.FirstOrDefault(s => 
    s.CarrierName == "VSP" && 
    s.PlanName == "VSP CHOICE");

var eligibilityInfo = new EligibilityInfo
{
    CarrierName = carrierPlan.CarrierName,
    PlanName = carrierPlan.PlanName,
    AvgInsPayment = carrierPlan.AvgFinalInsPayment,
    AvgPatPayment = carrierPlan.AvgFinalPatPayment,
    AvgPaymentRate = carrierPlan.AvgPaymentRate,
    StdDevInsPayment = carrierPlan.StdDevInsPayment,
    OutstandingRate = carrierPlan.OutstandingRate
};
```

### Option 2: Calculate from Your Database

```sql
SELECT 
    CarrierName,
    PlanName,
    AVG(InsurancePayment) as AvgInsPayment,
    AVG(PatientPayment) as AvgPatPayment,
    AVG(InsurancePayment / NULLIF(TotalBilled, 0)) as AvgPaymentRate,
    STDEV(InsurancePayment) as StdDevInsPayment,
    SUM(CASE WHEN Outstanding > 0 THEN 1 ELSE 0 END) * 1.0 / COUNT(*) as OutstandingRate
FROM Claims
WHERE StatusCode = 'PAID'
  AND ServiceDate >= DATEADD(year, -1, GETDATE())
GROUP BY CarrierName, PlanName
```

## Error Handling

```csharp
var result = await _pricingService.GetOrderPricingAsync(...);

if (!result.IsSuccess)
{
    // Log the error
    _logger.LogError("Pricing failed: {Error}", result.ErrorMessage);
    
    // Fallback to default pricing or manual entry
    return GetDefaultPricing(order);
}

// Check confidence level
if (result.Data.Confidence < 0.6m)
{
    _logger.LogWarning("Low confidence pricing: {Confidence:P0}", result.Data.Confidence);
    // Maybe flag for manual review
}
```

## Testing

See `OrderPricingExample.cs` for complete examples of:
- Eyeglass order pricing
- Contact lens order pricing
- Exam order pricing
- Batch pricing

## Performance

- **Single prediction**: ~100-200ms
- **Batch (100 orders)**: ~10-15 seconds
- **ML service**: Must be running on `http://localhost:5001`

## Requirements

1. **ML Prediction Service** must be running:
   ```bash
   cd MLModelTraining
   python3 ml_prediction_service.py 5001
   ```

2. **Trained Models** must exist:
   - `models/xgb_insurance.pkl`
   - `models/xgb_patient.pkl`
   - `models/feature_config.json`
   - `models/label_encoders.pkl`
   - `models/scaler.pkl`

3. **Patient and Eligibility Data** from your database

## Next Steps

1. ✅ Models are trained and ready
2. ✅ ML prediction service is running
3. ✅ OrderPricingService is implemented
4. 🔲 Integrate with your order entry system
5. 🔲 Add real-time pricing UI
6. 🔲 Connect to your patient/eligibility database
7. 🔲 Test with production data
8. 🔲 Monitor pricing accuracy vs actuals
