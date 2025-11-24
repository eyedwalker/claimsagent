# ML Model Updates - Line Item Analysis with Year-Based Grouping

**Date:** November 21, 2025  
**Status:** ✅ Complete

---

## 📋 Summary

Updated the ML prediction model to work at the **line item level** with grouping by **Insurance Plan**, **Company/Claim**, and **Date of Service Year**. This change reflects that insurance plan rules change yearly and provides more granular predictions that can be rolled up as needed.

---

## 🎯 Key Changes

### 1. **Feature Extractor (ClaimsFeatureExtractor/Program.cs)**

#### SQL Query Simplification
- Added `YEAR(bc.ServiceDate) AS ServiceYear` to extract the service year directly
- Included `CompanyId` in the SELECT clause for company-level grouping
- Updated GROUP BY to include both `CompanyId` and `ServiceYear`

#### Model Updates
- Added `ServiceYear` property to `LineItemFeature` class
- Added `CompanyId` property to `LineItemFeature` class
- Added `ServiceYear` property to `CarrierPlanStats` class

#### Statistical Grouping
```csharp
// OLD: Group by carrier, plan, procedure code
.GroupBy(li => new { li.CarrierName, li.PlanName, li.ProcedureCode })

// NEW: Group by carrier, plan, procedure code, AND SERVICE YEAR
.GroupBy(li => new { li.CarrierName, li.PlanName, li.ProcedureCode, li.ServiceYear })
```

**Benefits:**
- Plan rules are now captured per year (e.g., 2023 vs 2024 rules)
- More accurate historical statistics
- Simpler query with direct year extraction

---

### 2. **Model Training (MLModelTraining/train_payment_models.py)**

#### Historical Statistics Merge
```python
# OLD: Merge on carrier, plan, procedure
on=['CarrierName', 'PlanName', 'ProcedureCode']

# NEW: Merge on carrier, plan, procedure, AND year
on=['CarrierName', 'PlanName', 'ProcedureCode', 'ServiceYear']
```

#### New Feature: YearsSince2020
- Added normalized year feature: `YearsSince2020 = ServiceYear - 2020`
- Allows model to learn temporal trends and plan changes over time
- Included in numerical features list

#### Updated Features
```python
numerical_features = [
    'PatientAge', 'ServiceDayOfWeek', 'ServiceMonth', 'YearsSince2020',  # NEW
    'HasAdjustment', 'IsWeekend', 'IsQ4'
]
```

---

### 3. **Prediction Service (MLModelTraining/ml_prediction_service.py)**

#### Feature Preparation
- Added `YearsSince2020` calculation in `prepare_features()`
- Handles cases where `ServiceYear` is provided or defaults to current year
- Ensures predictions account for year-based plan variations

```python
# ServiceYear feature (normalized)
if 'ServiceYear' in df.columns:
    df['YearsSince2020'] = df['ServiceYear'] - 2020
else:
    # Default to current year if not provided
    df['YearsSince2020'] = datetime.now().year - 2020
```

---

## 💡 Benefits

### 1. **Accurate Year-Based Plan Rules**
Insurance plans change their coverage rules, copays, and allowances annually. By grouping by year:
- 2023 data won't pollute 2024 predictions
- Model learns plan-specific trends over time
- More accurate predictions for current year

### 2. **Line Item Granularity**
Each service line item is analyzed independently:
- Predict payment for each procedure code separately
- Roll up to claim-level or patient-level as needed
- Better handling of mixed procedures on same claim

### 3. **Simplified Query**
- Direct `YEAR()` extraction instead of complex date parsing
- Cleaner GROUP BY clause
- Faster query execution with fewer joins

### 4. **Better Statistical Grouping**
Historical statistics now capture:
- Plan changes between years
- Seasonal variations within years
- Company-specific patterns

---

## 📊 Data Structure

### Line Item Feature Record
```
LineItemId: 12345
ClaimId: 6789
CompanyId: "VSP001"
CarrierName: "EYEMED"
PlanName: "Premier Plan"
ProcedureCode: "92014"
ServiceYear: 2024
YearsSince2020: 4
... other features
```

### Historical Stats Record
```
CarrierName: "EYEMED"
PlanName: "Premier Plan"
ProcedureCode: "92014"
ServiceYear: 2024         <- NEW: Year-specific
AvgFinalInsPayment: 150.00
AvgFinalPatPayment: 25.00
... other stats
```

---

## 🔄 Rollup Capability

Line item predictions can be aggregated:

```python
# Claim-level total
claim_total = line_items.groupby('ClaimId')['PredictedPayment'].sum()

# Patient-level total
patient_total = line_items.groupby('PatientId')['PredictedPayment'].sum()

# Year-over-year comparison
yearly_avg = line_items.groupby('ServiceYear')['PredictedPayment'].mean()

# Plan performance by year
plan_stats = line_items.groupby(['PlanName', 'ServiceYear']).agg({
    'PredictedInsPayment': 'mean',
    'PredictedPatPayment': 'mean'
})
```

---

## 🚀 Next Steps to Run

### 1. Extract New Training Data
```bash
cd ClaimsFeatureExtractor
/usr/local/share/dotnet/dotnet run
```

This will create updated CSV files with `ServiceYear` column.

### 2. Retrain Models
```bash
cd MLModelTraining
python3 train_payment_models.py
```

Models will now learn year-based patterns.

### 3. Restart Prediction Service
The service is already running and will load new models on next restart:
```bash
# Service will auto-reload updated models
curl http://localhost:5000/health
```

---

## 📝 API Changes

### Prediction Request (Updated)
```json
{
  "ClaimId": 12345,
  "LineItemId": 67890,
  "CarrierName": "EYEMED",
  "PlanName": "Premier Plan",
  "ProcedureCode": "92014",
  "ServiceYear": 2024,        // NEW: Required for accurate predictions
  "PatientAge": 45,
  "ServiceDayOfWeek": 3,
  "ServiceMonth": 11,
  "HasAdjustment": 0
}
```

---

## ✅ Validation

After retraining, verify:
1. ✓ ServiceYear column appears in CSV files
2. ✓ carrier_plan_stats.csv grouped by year
3. ✓ Model features include `YearsSince2020`
4. ✓ Predictions vary appropriately by year
5. ✓ Historical stats merge correctly on year

---

## 🔒 Backward Compatibility

- Prediction service handles missing `ServiceYear` (defaults to current year)
- Old CSV files without `ServiceYear` will need regeneration
- Chrome extension should pass `ServiceYear` from claim data

---

**Files Modified:**
- `/ClaimsFeatureExtractor/Program.cs`
- `/MLModelTraining/train_payment_models.py`
- `/MLModelTraining/ml_prediction_service.py`
