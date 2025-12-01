# CRITICAL UPDATE: Actual Payment Fields Added
**Date:** November 26, 2025  
**Impact:** HIGH - Changes target variable for ML model training

---

## 🎯 Problem Identified

**Previous extraction was using CALCULATED values, not ACTUAL payments!**

### What We Were Using (WRONG):
```python
# Old calculation - INCORRECT
InsuranceBenefit = RetailPrice - BilledAmount
PatientResponsibility = BilledAmount
```

### What We Should Use (CORRECT):
```sql
-- Actual payments from BillingTransaction table
InsurancePayment = SUM(CASE WHEN TransTypeId = 1 THEN Amount ELSE 0 END)
PatientPayment = SUM(CASE WHEN TransTypeId = 2 THEN Amount ELSE 0 END)
```

---

## ✅ Verification from UI

**ClaimId: 6633675 (VSP) - Verified on 11/26/2025**

| Line Item | Procedure | Retail | Allowance | Copay | UI "Amount Paid" | Our InsurancePayment | Match? |
|-----------|-----------|--------|-----------|-------|------------------|---------------------|--------|
| 21864427  | V2020 (Frame) | $234.00 | $150.80 | $0.00 | **$99.50** | **$99.50** | ✅ |
| 21864428  | V2100 (Lens) | $60.00 | $60.00 | $25.00 | **$8.75** | **$8.75** | ✅ |
| 21864429  | V2100 (Lens) | $60.00 | $60.00 | $25.00 | **$8.75** | **$8.75** | ✅ |
| 21864430  | V2784 (Poly) | $80.00 | $47.00 | $0.00 | **-$19.00** | **-$19.00** | ✅ |

**Total Paid in UI:** $98.00  
**Total InsurancePayment:** $98.00 ✅

---

## 📊 Changes Made to `extract_carriers_2024_2025.py`

### 1. Added BillingTransaction Join
```sql
LEFT JOIN BillingTransaction bt WITH (NOLOCK)
    ON bt.LineItemId = li.LineItemId
```

### 2. Added Actual Payment Fields
```sql
-- TransTypeId = 1: Insurance Payment (carrier payment received)
ISNULL(SUM(CASE WHEN bt.TransTypeId = 1 THEN bt.Amount ELSE 0 END), 0) AS InsurancePayment,

-- TransTypeId = 2: Patient Payment  
ISNULL(SUM(CASE WHEN bt.TransTypeId = 2 THEN bt.Amount ELSE 0 END), 0) AS PatientPayment
```

### 3. Added GROUP BY Clause
Since we're aggregating payments per line item, added GROUP BY for all non-aggregated fields.

### 4. Updated Feature Engineering
```python
# NEW: Use actual payments as target variables
df['InsurancePayment']  # From BillingTransaction - THIS IS WHAT WE PREDICT!
df['PatientPayment']    # From BillingTransaction
df['TotalPaid'] = df['InsurancePayment'] + df['PatientPayment']

# NEW: Coverage rates based on ACTUAL payments
df['ActualInsuranceCoverageRate'] = InsurancePayment / RetailPrice
df['ActualPatientPayRate'] = PatientPayment / RetailPrice

# NEW: Expected vs Actual (useful for anomaly detection)
df['ExpectedInsurancePay'] = Allowance - Copay
df['PaymentDifference'] = InsurancePayment - ExpectedInsurancePay
```

### 5. Updated Summary Statistics
Now includes:
- `avg_insurance_payment` - Average actual insurance payment
- `avg_patient_payment` - Average actual patient payment  
- `actual_insurance_rate` - Actual coverage rate
- `actual_patient_rate` - Actual patient payment rate

---

## 🔍 Why This Matters

### Previous Model Was Training On:
- **InsuranceBenefit** = RetailPrice - BilledAmount (calculated, not actual)
- This is NOT what insurance actually paid!
- Example: Frame with $234 retail, $99.50 billed → Old calc would say $134.50, but actual payment was $99.50

### New Model Will Train On:
- **InsurancePayment** = Actual amount from `BillingTransaction` table
- This matches the "Amount Paid" shown in Eyefinity UI
- This is the ground truth of what carriers actually pay!

---

## 📋 Next Steps

1. ✅ **DONE:** Updated `extract_carriers_2024_2025.py`
2. **TODO:** Re-extract data with new fields
3. **TODO:** Update `extract_item_level_features.py` (if used)
4. **TODO:** Update `extract_ml_features.py` (if used)  
5. **TODO:** Update `extract_by_carrier.py` (if used)
6. **TODO:** Retrain ML models with correct target variable
7. **TODO:** Update API prediction service to use new field names

---

## ⚠️ Impact on Existing Data

**All previously extracted data is INVALID for training!**

The old CSV files have:
- `InsuranceBenefit` - CALCULATED (wrong)
- `PatientResponsibility` - May not match actual payment

The new CSV files will have:
- `InsurancePayment` - ACTUAL (correct) ✅
- `PatientPayment` - ACTUAL (correct) ✅
- `ExpectedInsurancePay` - For comparison
- `PaymentDifference` - Shows discrepancies

**Must re-extract all carrier data before retraining models!**

---

## 🎓 Transaction Type Reference

From C# code analysis (`ClaimDetails.aspx.cs`):

| TransTypeId | Name | Description | Used For |
|-------------|------|-------------|----------|
| 1 | CLAIM_BILLED | Claim billed to carrier | Creates InsAR |
| 2 | CARRIER_PAYMENT_RECVD | **Insurance payment received** | **Amount Paid** ✅ |
| 3 | PATIENT_PAYMENT_RECVD | Patient payment received | Patient pay |
| 4 | CARRIER_ADJUSTMENT | Carrier adjustment | Adjustments |
| 5 | Manual_Claim_Update | Manual update | Corrections |
| 6 | CLAIM_SENT_TO_DIRECT_BILLING | Billed to patient | Creates PatAR |
| 7 | CLAIM_SENT_TO_COLLECTIONS | Collections | Collections |
| 8 | CLAIM_WRITTEN_OFF | Write-off | Write-offs |

**Key:** TransTypeId = 2 (CARRIER_PAYMENT_RECVD) is the actual insurance payment!

---

## 📞 Contact
For questions about this update, check with the ML team or review the verification SQL in `verify_fully_paid_claims.sql`.
