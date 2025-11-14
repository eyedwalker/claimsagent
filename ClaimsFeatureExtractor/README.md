# Claims Feature Extractor

## Purpose
Extract training data from fully-paid claims for payment prediction ML models.

## What It Does

### Step 1: Identify Fully Paid Claims
- Queries last 18 months of claims
- Filters for fully paid (TotalAR = 0)
- Excludes invalid service dates (future/past cutoff)
- **Output:** `fully_paid_claims.csv`

### Step 2: Extract Line Item Features
- Gets procedure codes, modifiers, diagnoses
- Captures initial estimates (charge, copay, allowance)
- Captures final actuals (insurance payment, patient payment, adjustments)
- Calculates variance between estimate and actual
- **Output:** `line_item_features.csv`

### Step 3: Calculate Statistics
- Groups by procedure code and place of service
- Calculates average payments, variance, payment rates
- Identifies high-variance procedures
- **Output:** `carrier_plan_stats.csv`

## Output Files

| File | Contents | Use |
|------|----------|-----|
| `fully_paid_claims.csv` | Claim-level data | Training labels, claim context |
| `line_item_features.csv` | Line item details + payments | Primary ML training data |
| `carrier_plan_stats.csv` | Historical statistics | Feature engineering, lookup tables |

## Configuration

Edit `appsettings.json`:

```json
{
  "FeatureExtraction": {
    "MonthsBack": 18,           // How far back to query
    "MinServiceDate": "2020-01-01",  // Exclude dates before this
    "OutputDirectory": "./output",    // Where to save CSVs
    "BatchSize": 10000           // Batch size for processing
  }
}
```

## Usage

```bash
cd ClaimsFeatureExtractor
dotnet run
```

## Expected Output

**Console:**
- Database connection confirmation
- Progress updates per batch
- Row counts for each file
- Top 10 carriers
- Data quality metrics

**Files:**
- 3 CSV files in `./output/` directory
- Fully compatible with Excel, Python pandas, R, etc.

## Estimated Runtime

- **Fully Paid Claims Query:** 2-5 minutes (with 18 months filter)
- **Line Item Extraction:** 10-20 minutes (depends on claim count)
- **Statistics Calculation:** 1-2 minutes (in-memory)
- **Total:** ~15-30 minutes for 18 months of data

## Disk Space

- **fully_paid_claims.csv:** ~500 MB (estimated 5-6M claims)
- **line_item_features.csv:** ~2-3 GB (estimated 15-20M line items)
- **carrier_plan_stats.csv:** ~50 MB
- **Total:** ~3-4 GB

## Key Features

✅ Uses `NOLOCK` hints for performance  
✅ Filters `IsCurrent = 1` on versioned tables  
✅ Excludes future service dates (data quality)  
✅ Batched processing to avoid memory issues  
✅ Extended timeouts (300 seconds) for large queries  
✅ CSV output for universal compatibility

## Next Steps

After extraction:
1. Load CSVs into Python/R/SQL for analysis
2. Join with carrier/plan/diagnosis lookup tables
3. Split into train/validation/test sets
4. Train ML models (XGBoost, LightGBM, etc.)
5. Evaluate on held-out test set

## Troubleshooting

**"Timeout Expired" Error:**
- Reduce `MonthsBack` to 12 or 6 months
- Run during off-peak hours
- Ensure database isn't under heavy load

**"Out of Memory" Error:**
- Reduce `BatchSize` in appsettings.json
- Process in smaller date ranges
- Close other applications

**Empty CSV Files:**
- Check date filters (might be excluding all data)
- Verify database has fully-paid claims in the date range
- Check connection string

## Data Dictionary

### fully_paid_claims.csv

| Column | Type | Description |
|--------|------|-------------|
| ClaimId | int | Unique claim identifier |
| ServiceDate | date | Date service was provided |
| CompanyId | string | Practice/company ID |
| CarrierId | string | Insurance carrier ID |
| CarrierName | string | Insurance carrier name |
| PlanId | int | Insurance plan ID |
| PlanName | string | Insurance plan name |
| OfficeNum | string | Office location |
| PatientAge | int | Patient age at service date |
| PatientSex | string | M/F |
| TotalLineItems | int | Number of line items in claim |
| TotalCharges | decimal | Sum of all charges |
| TotalInsAR | decimal | Should be 0 (fully paid) |
| TotalPatAR | decimal | Should be 0 (fully paid) |

### line_item_features.csv

| Column | Type | Description |
|--------|------|-------------|
| LineItemId | int | Unique line item ID |
| ClaimId | int | Parent claim ID |
| ProcedureCode | string | CPT/HCPCS code |
| ModifierCode1/2 | string | Procedure modifiers |
| PlaceOfService | string | Service location code |
| DiagnosisPointer | string | Links to diagnosis codes |
| InitialChargeAmount | decimal | Original billed amount |
| InitialAllowance | decimal | Estimated insurance allowance |
| InitialCopay | decimal | Estimated copay |
| InitialInsDiscount | decimal | Estimated insurance discount |
| FinalInsPayment | decimal | Actual insurance payment |
| FinalPatPayment | decimal | Actual patient payment |
| FinalAdjustment | decimal | Total adjustments/write-offs |
| InsPaymentVariance | decimal | Final - Initial insurance payment |
| PatPaymentVariance | decimal | Final - Initial patient payment |

### carrier_plan_stats.csv

| Column | Type | Description |
|--------|------|-------------|
| ProcedureCode | string | CPT/HCPCS code |
| PlaceOfService | string | Service location |
| ClaimCount | int | Number of claims with this procedure |
| LineItemCount | int | Number of line items |
| AvgChargeAmount | decimal | Average billed amount |
| AvgFinalInsPayment | decimal | Average insurance payment |
| AvgFinalPatPayment | decimal | Average patient payment |
| AvgCopay | decimal | Average copay |
| StdDevInsPayment | decimal | Standard deviation of insurance payment |
| InsPaymentRate | decimal | % of charge paid by insurance |
| PatPaymentRate | decimal | % of charge paid by patient |
| AvgInsPaymentVariance | decimal | Average estimate error |
| HighVarianceCount | int | Count with >20% variance |

## Privacy & Security

✅ **De-identified Data:**  
Database is already de-identified for ML use without HIPAA concerns.

✅ **Read-Only Access:**  
Uses `NOLOCK` hints and read-only queries. Does not modify database.

✅ **Local Storage:**  
CSV files saved locally. Ensure proper access controls on output directory.
