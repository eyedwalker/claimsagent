# Claims Projector Engine - User Guide

**Version:** 1.0  
**Date:** November 21, 2025  
**Status:** ✅ Production Ready

---

## 📋 Overview

The **Claims Projector Engine** is an ML-powered system that predicts insurance and patient payments for healthcare claims **before submission**. It analyzes line items by insurance plan and company, projecting costs, copays, receivables, and providing actionable recommendations.

### Key Features

- **🤖 ML-Powered Predictions** - Real-time predictions using XGBoost models
- **📊 Historical Benchmarking** - Compare predictions against historical averages
- **⚠️ Risk Analysis** - Identify high-risk procedures requiring pre-authorization
- **💡 Smart Recommendations** - Actionable insights to maximize reimbursement
- **🎯 Multi-Carrier Comparison** - Compare projections across insurance carriers
- **📈 Line Item Granularity** - Predict each procedure independently

---

## 🏗️ Architecture (VBD Pattern)

```
ClaimProjectionManager (Orchestration)
    ↓
ClaimProjectionEngine (Business Logic + ML Integration)
    ↓
ClaimProjectionAccessor (Data Access)
    ↓
SQL Server + ML Service (http://localhost:5000)
```

### Components

#### **Domain Models** (`ClaimsMLFramework/Domain/ClaimProjection.cs`)
- `ClaimProjection` - Complete claim with predicted payments
- `LineItemProjection` - Individual procedure with ML predictions
- `ClaimProjectionRequest` - Input for building projections
- `LineItemRequest` - Input for individual procedures

#### **Accessor** (`Infrastructure/Accessors/ClaimProjectionAccessor.cs`)
- Retrieves historical payment statistics from database
- Grouped by carrier, plan, procedure code, and **service year**
- Supports bulk queries for efficiency

#### **Engine** (`Application/Engines/ClaimProjectionEngine.cs`)
- Calls ML service for predictions
- Combines ML predictions with historical data
- Calculates denial risk and variance analysis
- Generates recommendations

#### **Manager** (`Application/Managers/ClaimProjectionManager.cs`)
- Orchestrates projection workflow
- Performs risk analysis
- Generates business insights
- Supports scenario comparisons

---

## 🚀 Quick Start

### 1. Start Required Services

```bash
# Terminal 1: ML Prediction Service
cd MLModelTraining
python3 ml_prediction_service.py

# Terminal 2: Claims Projector
cd ClaimsProjector
/usr/local/share/dotnet/dotnet run
```

### 2. Interactive Menu

```
SELECT AN OPTION:
  1 - Build VSP Comprehensive Exam Claim
  2 - Build EyeMed Routine Exam + Lenses Claim
  3 - Build Custom Claim (Interactive)
  4 - Compare Multiple Carriers
  5 - Exit
```

---

## 📊 Example Output

### VSP Comprehensive Exam Projection

```
Carrier: VSP / VSP CHOICE
Service Date: 2025-11-21
Patient: Age 45, Sex F

LINE ITEMS:
--------------------------------------------------------------------------
Code       Charge    Ins Pmt    Pat Pmt     Rate Risk      
--------------------------------------------------------------------------
92014      $250.00   $150.00     $25.00     70.0% LOW       
92015      $150.00    $80.00     $30.00     73.3% LOW       

FINANCIAL SUMMARY:
--------------------------------------------------------------------------
  Total Charges:             $400.00
  Expected Insurance:        $230.00
  Expected Patient:           $55.00
  Expected Total Payment:    $285.00
  Expected Adjustments:      $115.00
  Expected AR:                 $0.00
  Payment Rate:               71.3%
  Avg Confidence:               85%

RISK PROFILE:
--------------------------------------------------------------------------
  Overall Risk: LOW
  Risk Distribution: 0H / 0M / 2L

INSIGHTS:
--------------------------------------------------------------------------
  ✓ Excellent expected payment rate (71.3%)
  ✓ High confidence predictions (avg 85%)

ACTION ITEMS:
--------------------------------------------------------------------------
  (None - Low risk claim)
```

### Multi-Carrier Comparison

```
Carrier              Ins Payment  Pat Payment      Total    Rate Risk      
--------------------------------------------------------------------------------
VSP                     $150.00      $25.00     $175.00   70.0% LOW       
EYEMED                  $140.00      $30.00     $170.00   68.0% LOW       
DAVIS VISION            $135.00      $35.00     $170.00   68.0% MEDIUM    

Best Option: VSP
```

---

## 💻 Programmatic Usage

### Basic Projection

```csharp
using ClaimsMLFramework.Application.Engines;
using ClaimsMLFramework.Application.Managers;
using ClaimsMLFramework.Domain;
using ClaimsMLFramework.Infrastructure.Accessors;

// Setup services
var accessor = new ClaimProjectionAccessor(connectionString, logger);
var engine = new ClaimProjectionEngine(accessor, engineLogger);
var manager = new ClaimProjectionManager(engine, managerLogger);

// Create request
var request = new ClaimProjectionRequest
{
    CarrierName = "VSP",
    PlanName = "VSP CHOICE",
    ServiceDate = DateTime.Today,
    PatientAge = 45,
    PatientSex = "F",
    LineItems = new List<LineItemRequest>
    {
        new() { ProcedureCode = "92014", ChargeAmount = 250.00m },
        new() { ProcedureCode = "92015", ChargeAmount = 150.00m }
    }
};

// Build projection
var result = await manager.BuildAndAnalyzeClaimAsync(request);

if (result.IsSuccess)
{
    var analysis = result.Data;
    Console.WriteLine($"Expected Payment: ${analysis.ExpectedInsPayment + analysis.ExpectedPatPayment:N2}");
    Console.WriteLine($"Payment Rate: {analysis.PaymentRate:F1}%");
    Console.WriteLine($"Risk Level: {analysis.OverallRisk}");
}
```

### Compare Scenarios

```csharp
var scenarios = new List<ClaimProjectionRequest>
{
    new() { CarrierName = "VSP", ... },
    new() { CarrierName = "EYEMED", ... },
    new() { CarrierName = "DAVIS VISION", ... }
};

var result = await manager.CompareScenarios(scenarios);

var bestOption = result.Data
    .OrderByDescending(a => a.PaymentRate)
    .First();

Console.WriteLine($"Best Carrier: {bestOption.Projection.CarrierName}");
```

---

## 🎯 Prediction Features

### Line Item Predictions

Each procedure receives:

| Feature | Description |
|---------|-------------|
| **PredictedInsPayment** | Expected insurance payment |
| **PredictedPatPayment** | Expected patient payment |
| **PredictedCopay** | Expected copay amount |
| **PredictedAdjustment** | Expected contractual adjustments |
| **PredictedAllowance** | Total allowed amount |
| **Confidence** | ML model confidence (0-1) |
| **DenialRisk** | Risk of denial/rejection (0-1) |

### Historical Benchmarks

| Benchmark | Description |
|-----------|-------------|
| **HistoricalAvgInsPayment** | Average insurance payment (last 2 years) |
| **HistoricalAvgPatPayment** | Average patient payment |
| **HistoricalPaymentRate** | Historical payment percentage |
| **HistoricalStdDev** | Payment variation |
| **HistoricalSampleSize** | Number of historical claims |

### Variance Analysis

| Metric | Description |
|--------|-------------|
| **PredictedPaymentRate** | Predicted payment as % of charge |
| **VarianceFromHistorical** | Difference from historical average |
| **VariancePct** | Variance as percentage |
| **IsHighVariance** | True if variance > 20% |

---

## ⚠️ Risk Assessment

### Risk Levels

| Level | DenialRisk | Action Required |
|-------|------------|-----------------|
| **CRITICAL** | > 70% | Pre-authorization mandatory |
| **HIGH** | 50-70% | Pre-authorization recommended |
| **MEDIUM** | 30-50% | Verify benefits before submission |
| **LOW** | < 30% | Standard processing |

### Risk Factors

The engine calculates denial risk based on:

1. **Low Confidence** - ML predictions < 70% confidence
2. **High Variance** - Deviation > 20% from historical
3. **Low Sample Size** - Less than 10 historical claims
4. **Large Adjustments** - Expected adjustment > 50% of charge
5. **Zero Payment** - No expected insurance or patient payment

---

## 💡 Recommendations

### Automatic Recommendations

The engine generates recommendations such as:

- **"HIGH RISK: Pre-authorization recommended before submission"**
- **"Variance alert: +25.3% from historical average"**
- **"Low confidence prediction - verify benefits before submission"**
- **"Limited historical data (n=5) - verify coverage"**
- **"Large expected adjustment ($150.00) - review pricing"**
- **"Consider adding modifier to improve reimbursement"**
- **"High patient responsibility - consider payment plan"**

---

## 📈 Business Insights

### Financial Insights

- ✓ Excellent payment rate (> 90%)
- ⚠️ Low payment rate (< 50%)
- 💰 High patient responsibility (> 40%)
- 📊 Significant expected AR (> 30% of charges)

### Confidence Insights

- ✓ High confidence predictions (> 85%)
- ⚠️ Low confidence predictions (< 60%)

### Risk Insights

- 🚨 Contains high-risk procedures

---

## 🔧 Configuration

### appsettings.json

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=...;Database=blink_copy;..."
  },
  "MLService": {
    "BaseUrl": "http://localhost:5000",
    "TimeoutSeconds": 30
  }
}
```

### ML Service Requirements

- **URL**: `http://localhost:5000`
- **Endpoint**: `POST /predict`
- **Input**: Array of line item features
- **Output**: Array of predictions with confidence scores

---

## 📊 Data Flow

```
1. User Request (Carrier, Plan, Procedures, Service Date)
          ↓
2. ClaimProjectionAccessor
   - Query historical stats (grouped by year)
   - Bulk retrieval for efficiency
          ↓
3. ClaimProjectionEngine
   - Call ML service for predictions
   - Combine ML + historical data
   - Calculate risk & variance
   - Generate recommendations
          ↓
4. ClaimProjectionManager
   - Analyze projection
   - Generate insights
   - Create action items
          ↓
5. ClaimProjectionAnalysis
   - Financial summary
   - Risk profile
   - Recommendations
```

---

## 🎓 Use Cases

### 1. **Pre-Submission Validation**

Before submitting a claim:
- Check expected payment vs. charges
- Identify high-risk procedures
- Verify coverage requirements

### 2. **Billing Optimization**

Compare scenarios:
- Different insurance carriers
- With/without modifiers
- Alternative procedure codes

### 3. **Patient Communication**

Estimate costs:
- Expected insurance coverage
- Patient responsibility
- Payment plan recommendations

### 4. **Revenue Forecasting**

Project cash flow:
- Expected payments by date
- Expected adjustments
- Expected AR aging

### 5. **Denial Prevention**

Identify risks:
- Procedures requiring pre-auth
- Low-confidence predictions
- High variance from norms

---

## 🔍 Advanced Features

### Year-Based Plan Rules

The engine respects that insurance plans change rules annually:
- Queries historical data by service year
- 2023 data won't affect 2024 predictions
- Captures plan-specific trends over time

### Bulk Historical Queries

For efficiency, historical statistics are retrieved in bulk:
- Single query for all procedures
- Reduces database round-trips
- Improves performance

### Fallback Logic

If ML service is unavailable:
- Falls back to historical averages
- Adjusts confidence scores accordingly
- Still provides risk analysis

---

## ✅ Testing

### Unit Test Example

```csharp
[Fact]
public async Task ProjectClaim_ShouldReturnValidProjection()
{
    // Arrange
    var request = new ClaimProjectionRequest
    {
        CarrierName = "VSP",
        PlanName = "VSP CHOICE",
        ServiceDate = DateTime.Today,
        LineItems = new List<LineItemRequest>
        {
            new() { ProcedureCode = "92014", ChargeAmount = 250m }
        }
    };

    // Act
    var result = await _manager.BuildAndAnalyzeClaimAsync(request);

    // Assert
    Assert.True(result.IsSuccess);
    Assert.NotNull(result.Data.Projection);
    Assert.Equal(1, result.Data.Projection.LineItems.Count);
    Assert.True(result.Data.ExpectedInsPayment > 0);
}
```

---

## 🚧 Troubleshooting

### ML Service Not Responding

```bash
# Check ML service status
curl http://localhost:5000/health

# Restart if needed
cd MLModelTraining
python3 ml_prediction_service.py
```

### Low Historical Sample Size

If procedures show "Limited historical data":
- Use wider date range
- Check carrier/plan name spelling
- Verify procedure code is valid

### Zero Payment Predictions

If predictions are $0:
- Procedure may not be covered
- Plan may have specific requirements
- Check for missing modifiers

---

## 📚 API Reference

### ClaimProjectionManager

```csharp
Task<Result<ClaimProjectionAnalysis>> BuildAndAnalyzeClaimAsync(ClaimProjectionRequest request)
Task<Result<List<ClaimProjectionAnalysis>>> CompareScenarios(List<ClaimProjectionRequest> scenarios)
```

### ClaimProjectionEngine

```csharp
Task<Result<ClaimProjection>> ProjectClaimAsync(ClaimProjectionRequest request)
```

### ClaimProjectionAccessor

```csharp
Task<Result<CarrierProcedureStats?>> GetHistoricalStatsAsync(string carrier, string plan, string procedure, int year)
Task<Result<List<CarrierProcedureStats>>> GetBulkHistoricalStatsAsync(string carrier, string plan, List<string> procedures, int year)
```

---

## 🎯 Best Practices

1. **Always check confidence scores** - Low confidence means uncertain prediction
2. **Review high-risk items** - Obtain pre-authorization when recommended
3. **Compare multiple carriers** - Find the best reimbursement option
4. **Use historical benchmarks** - Large variances warrant investigation
5. **Update ML models regularly** - Retrain as plan rules change

---

## 📞 Support

### Documentation

- `DEV_SPEC.md` - System architecture
- `ML_MODEL_UPDATES.md` - ML model details
- `DATABASE_RELATIONSHIPS.md` - Database schema

### Components Location

- **Domain**: `/ClaimsMLFramework/Domain/ClaimProjection.cs`
- **Accessor**: `/ClaimsMLFramework/Infrastructure/Accessors/ClaimProjectionAccessor.cs`
- **Engine**: `/ClaimsMLFramework/Application/Engines/ClaimProjectionEngine.cs`
- **Manager**: `/ClaimsMLFramework/Application/Managers/ClaimProjectionManager.cs`
- **Console App**: `/ClaimsProjector/Program.cs`

---

**Built with:** .NET 8, ML.NET, XGBoost, SQL Server, VBD Architecture
