# Claims Payment Prediction ML Pipeline

## Business Problem

**Goal:** Predict accurate initial claim estimates (insurance payment, copay, patient responsibility) based on historical fully-paid claims.

**Why:** Current estimates are often inaccurate, leading to:
- Patient billing issues
- AR write-offs
- Revenue cycle delays
- Patient satisfaction problems

**Solution:** Train ML models on 18 months of fully-paid claims to predict what final payments will be, so initial estimates are more accurate.

---

## Data Foundation

### Source Tables
- `BillingClaim` - Claim header with service date, company
- `BillingClaimData` (IsCurrent=1) - Carrier, plan, patient, provider details
- `BillingClaimLineItem` - Line items with charges
- `BillingLineDetails` (IsCurrent=1) - Procedure codes, modifiers
- `BillingLineItemCurrentAR` - Final AR (filter for fully paid)
- `BillingTransaction` - Payment history (actual payments received)
- `BillingClaimChangeDetail` - Audit trail of estimate changes

### Data Scope
- **Time Range:** Last 18 months from current date
- **Service Date Filter:** `>= '2020-01-01' AND <= GETDATE()` (exclude bad future dates)
- **Payment Status:** Fully paid only (`TotalAR = 0`)
- **Volume Estimate:** 5-6 million claims, 15-20 million line items

---

## Phase 1: Feature Engineering

### Step 1.1: Extract Fully Paid Claims
```sql
CREATE TABLE #FullyPaidClaims (
    ClaimId INT,
    ServiceDate DATE,
    CompanyId VARCHAR(20),
    CarrierId VARCHAR(50),
    CarrierName VARCHAR(200),
    PlanId INT,
    PlanName VARCHAR(200),
    OfficeNum VARCHAR(20),
    PatientAge INT,
    PatientSex VARCHAR(1),
    DaysToFullyPaid INT,
    TotalLineItems INT
);

INSERT INTO #FullyPaidClaims
SELECT 
    bc.ClaimId,
    bc.ServiceDate,
    bc.CompanyID AS CompanyId,
    bcd.CarrierId,
    bcd.CarrierName,
    bcd.PlanId,
    bcd.PlanName,
    bcd.OfficeNum,
    DATEDIFF(YEAR, bcd.PatientDob, bc.ServiceDate) AS PatientAge,
    bcd.PatientSex,
    DATEDIFF(DAY, bc.ServiceDate, MAX(bt.TransactionDate)) AS DaysToFullyPaid,
    COUNT(DISTINCT li.LineItemId) AS TotalLineItems
FROM BillingClaim bc WITH (NOLOCK)
INNER JOIN BillingClaimData bcd WITH (NOLOCK) ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
INNER JOIN BillingClaimLineItem li WITH (NOLOCK) ON li.ClaimId = bc.ClaimId
LEFT JOIN BillingLineItemCurrentAR ar WITH (NOLOCK) ON ar.LineItemId = li.LineItemId
LEFT JOIN BillingTransaction bt WITH (NOLOCK) ON bt.LineItemId = li.LineItemId
WHERE bc.ServiceDate >= DATEADD(MONTH, -18, GETDATE())
  AND bc.ServiceDate <= GETDATE()
  AND bc.ServiceDate >= '2020-01-01'  -- Exclude bad dates
GROUP BY 
    bc.ClaimId, bc.ServiceDate, bc.CompanyID,
    bcd.CarrierId, bcd.CarrierName, bcd.PlanId, bcd.PlanName, bcd.OfficeNum,
    bcd.PatientDob, bcd.PatientSex
HAVING SUM(ABS(ISNULL(ar.InsAR, 0)) + ABS(ISNULL(ar.PatAR, 0))) = 0;  -- Fully paid
```

### Step 1.2: Extract Line Item Features
```sql
CREATE TABLE #LineItemFeatures (
    LineItemId INT,
    ClaimId INT,
    ProcedureCode VARCHAR(10),
    ModifierCode1 VARCHAR(5),
    ModifierCode2 VARCHAR(5),
    PlaceOfService VARCHAR(5),
    DiagnosisPointer VARCHAR(10),
    
    -- Initial Estimates (what was billed)
    InitialChargeAmount DECIMAL(18,2),
    InitialAllowance DECIMAL(18,2),
    InitialCopay DECIMAL(18,2),
    InitialInsDiscount DECIMAL(18,2),
    
    -- Final Actuals (what was paid)
    FinalInsPayment DECIMAL(18,2),
    FinalPatPayment DECIMAL(18,2),
    FinalAdjustment DECIMAL(18,2),
    
    -- Variance
    InsPaymentVariance DECIMAL(18,2),
    PatPaymentVariance DECIMAL(18,2)
);

INSERT INTO #LineItemFeatures
SELECT 
    li.LineItemId,
    li.ClaimId,
    bld.ProcedureCode,
    bld.ModifierCode1,
    bld.ModifierCode2,
    bld.PlaceOfService,
    bld.DiagnosisPointer,
    
    -- Initial
    li.ChargeAmount AS InitialChargeAmount,
    li.AllowanceAmount AS InitialAllowance,
    li.CopayAmount AS InitialCopay,
    li.InsuranceDiscountAmount AS InitialInsDiscount,
    
    -- Final (from transactions)
    SUM(CASE WHEN bt.TransTypeId = 1 THEN bt.Amount ELSE 0 END) AS FinalInsPayment,
    SUM(CASE WHEN bt.TransTypeId = 2 THEN bt.Amount ELSE 0 END) AS FinalPatPayment,
    SUM(CASE WHEN bt.TransTypeId IN (3,4) THEN bt.Amount ELSE 0 END) AS FinalAdjustment,
    
    -- Variance
    SUM(CASE WHEN bt.TransTypeId = 1 THEN bt.Amount ELSE 0 END) - ISNULL(li.InsurancePaidAmount, 0) AS InsPaymentVariance,
    SUM(CASE WHEN bt.TransTypeId = 2 THEN bt.Amount ELSE 0 END) - ISNULL(li.PatientPaidAmount, 0) AS PatPaymentVariance
FROM BillingClaimLineItem li WITH (NOLOCK)
INNER JOIN #FullyPaidClaims fpc ON fpc.ClaimId = li.ClaimId
INNER JOIN BillingLineDetails bld WITH (NOLOCK) ON bld.LineItemId = li.LineItemId AND bld.IsCurrent = 1
LEFT JOIN BillingTransaction bt WITH (NOLOCK) ON bt.LineItemId = li.LineItemId
GROUP BY 
    li.LineItemId, li.ClaimId,
    bld.ProcedureCode, bld.ModifierCode1, bld.ModifierCode2, bld.PlaceOfService, bld.DiagnosisPointer,
    li.ChargeAmount, li.AllowanceAmount, li.CopayAmount, li.InsuranceDiscountAmount,
    li.InsurancePaidAmount, li.PatientPaidAmount;
```

### Step 1.3: Aggregate Features by Carrier & Plan
```sql
CREATE TABLE ClaimPaymentFeatures (
    CarrierId VARCHAR(50),
    PlanId INT,
    ProcedureCode VARCHAR(10),
    PlaceOfService VARCHAR(5),
    
    -- Statistics
    ClaimCount INT,
    AvgChargeAmount DECIMAL(18,2),
    AvgFinalInsPayment DECIMAL(18,2),
    AvgFinalPatPayment DECIMAL(18,2),
    AvgCopay DECIMAL(18,2),
    StdDevInsPayment DECIMAL(18,2),
    
    -- Payment Rates
    InsPaymentRate DECIMAL(5,2),  -- % of charge paid by insurance
    PatPaymentRate DECIMAL(5,2),  -- % of charge paid by patient
    
    -- Timing
    AvgDaysToPayment INT,
    
    -- Variance
    AvgInsPaymentVariance DECIMAL(18,2),
    HighVarianceCount INT  -- Claims with >20% variance
);

INSERT INTO ClaimPaymentFeatures
SELECT 
    fpc.CarrierId,
    fpc.PlanId,
    lif.ProcedureCode,
    lif.PlaceOfService,
    
    COUNT(DISTINCT fpc.ClaimId) AS ClaimCount,
    AVG(lif.InitialChargeAmount) AS AvgChargeAmount,
    AVG(lif.FinalInsPayment) AS AvgFinalInsPayment,
    AVG(lif.FinalPatPayment) AS AvgFinalPatPayment,
    AVG(lif.InitialCopay) AS AvgCopay,
    STDEV(lif.FinalInsPayment) AS StdDevInsPayment,
    
    AVG(lif.FinalInsPayment / NULLIF(lif.InitialChargeAmount, 0) * 100) AS InsPaymentRate,
    AVG(lif.FinalPatPayment / NULLIF(lif.InitialChargeAmount, 0) * 100) AS PatPaymentRate,
    
    AVG(fpc.DaysToFullyPaid) AS AvgDaysToPayment,
    
    AVG(lif.InsPaymentVariance) AS AvgInsPaymentVariance,
    SUM(CASE WHEN ABS(lif.InsPaymentVariance / NULLIF(lif.InitialChargeAmount, 0)) > 0.2 THEN 1 ELSE 0 END) AS HighVarianceCount
FROM #FullyPaidClaims fpc
INNER JOIN #LineItemFeatures lif ON lif.ClaimId = fpc.ClaimId
WHERE lif.ProcedureCode IS NOT NULL
  AND lif.ProcedureCode != ''
GROUP BY 
    fpc.CarrierId, fpc.PlanId, lif.ProcedureCode, lif.PlaceOfService
HAVING COUNT(DISTINCT fpc.ClaimId) >= 10;  -- Minimum sample size
```

---

## Phase 2: ML Model Development

### Model Architecture

**Primary Model:** Gradient Boosting (XGBoost or LightGBM)

**Input Features (per line item):**
1. **Categorical:**
   - CarrierId
   - PlanId
   - ProcedureCode
   - ModifierCode1, ModifierCode2
   - PlaceOfService
   - DiagnosisPointer (first diagnosis)
   - OfficeNum
   - PatientSex
   
2. **Numerical:**
   - ChargeAmount
   - PatientAge
   - HistoricalInsPaymentRate (from features table)
   - HistoricalPatPaymentRate (from features table)
   - HistoricalAvgCopay (from features table)

**Target Variables (Multi-output regression):**
1. Insurance Payment Amount
2. Patient Payment Amount
3. Copay Amount
4. Allowance Amount

**Validation Strategy:**
- Stratified by carrier (ensure each carrier represented)
- Time-based split: Train on months 1-15, validate on months 16-18
- Cross-validation within training set

### Model Evaluation Metrics
- **MAE** (Mean Absolute Error) - Average $ error
- **MAPE** (Mean Absolute Percentage Error) - % error
- **R²** - Variance explained
- **By Carrier** - Performance breakdown by carrier

---

## Phase 3: Data Quality Analysis

### Anomaly Detection

1. **High Variance Claims**
   - Claims where actual payment differs >30% from estimate
   - Analyze by carrier, procedure code, and diagnosis
   
2. **Carrier-Specific Issues**
   - Carriers with consistently high variance
   - Patterns in rejection/adjustment codes
   
3. **Procedure Code Analysis**
   - Codes with high variability in payments
   - Codes that are frequently adjusted
   
4. **Temporal Patterns**
   - Payment timing by carrier
   - Seasonal variations in payment accuracy

### Quality Metrics
```sql
-- Claims with extreme variances
SELECT 
    fpc.CarrierName,
    fpc.PlanName,
    COUNT(*) AS ClaimCount,
    AVG(ABS(lif.InsPaymentVariance)) AS AvgVariance,
    AVG(ABS(lif.InsPaymentVariance) / NULLIF(lif.InitialChargeAmount, 0) * 100) AS AvgVariancePct
FROM #FullyPaidClaims fpc
INNER JOIN #LineItemFeatures lif ON lif.ClaimId = fpc.ClaimId
WHERE ABS(lif.InsPaymentVariance) / NULLIF(lif.InitialChargeAmount, 0) > 0.30
GROUP BY fpc.CarrierName, fpc.PlanName
ORDER BY AvgVariancePct DESC;
```

---

## Implementation Timeline

### Week 1: Feature Extraction
- Extract 18 months of fully-paid claims
- Build feature tables
- Validate data quality
- **Deliverable:** Feature dataset ready for ML

### Week 2: Model Development
- Train initial models per carrier
- Tune hyperparameters
- Cross-validate
- **Deliverable:** Trained models with performance metrics

### Week 3: Analysis & Refinement
- Analyze prediction errors
- Identify data quality issues
- Refine features
- **Deliverable:** Analysis report + improved models

### Week 4: Production Preparation
- Build prediction pipeline
- Create API endpoints (optional)
- Documentation
- **Deliverable:** Production-ready payment predictor

---

## Expected Outcomes

### Business Impact
- **Accuracy:** 80-90% of estimates within 15% of actual (target)
- **AR Reduction:** Fewer write-offs and adjustments
- **Patient Satisfaction:** More accurate upfront cost estimates
- **Revenue Cycle:** Faster payment processing

### Technical Deliverables
1. **ClaimPaymentFeatures** table (permanent)
2. Trained ML models (per carrier)
3. Prediction API
4. Performance dashboard
5. Data quality report

---

## Risk Mitigation

**Risk:** Insufficient training data for rare carriers/procedures
- **Mitigation:** Hierarchical model (carrier → plan → procedure)

**Risk:** Payment rules change over time
- **Mitigation:** Retrain models monthly with rolling 18-month window

**Risk:** Model doesn't capture complex rules
- **Mitigation:** Ensemble of models + rule-based overrides

**Risk:** Data quality issues
- **Mitigation:** Extensive validation in Phase 3

---

## Success Criteria

✅ **Minimum Viable Model:**
- MAE < $50 for insurance payments
- MAPE < 20% for all payment types
- Models for top 10 carriers (80% of volume)

✅ **Production Ready:**
- MAE < $30 for insurance payments
- MAPE < 15%
- Models for top 20 carriers (95% of volume)
- Real-time prediction API (<100ms)

---

## Next Steps

1. **Approve disk space** (40-50 GB)
2. **Create feature extraction scripts**
3. **Extract initial dataset** (last 18 months, fully paid)
4. **Build carrier statistics**
5. **Develop first ML model** (start with highest-volume carrier)
