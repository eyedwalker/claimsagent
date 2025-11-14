# Data Exploration Findings - blink_copy Database

**Date:** November 13, 2025  
**Database:** blink_copy (SQL Server 2019)  
**Tool:** ClaimsDataExplorer

---

## 🔥 CRITICAL FINDINGS

### 1. Database Scale

| Table | Approximate Rows |
|-------|-----------------|
| **BillingTransaction** | **282,202,147** (282 MILLION!) |
| **BillingLineDetails** | **119,909,320** (120 MILLION) |
| **BillingClaimLineItem** | **113,915,589** (114 MILLION) |
| **BillingClaimData** | **43,130,609** (43 MILLION - includes history) |
| **BillingClaim** | **35,321,307** (35 MILLION claims) |
| **BillingLineItemCurrentAR** | **20,276,551** (20 MILLION) |
| **BillingClaimChangeDetail** | **2,067,045** |
| **BillingClaimChangeHistory** | **560,231** |

**Impact:** 
- This is a **MASSIVE** production dataset
- Aggregate queries without indexes or date filters will timeout
- **MUST** use:
  - Date range filters (last 6 months, last year)
  - `WITH (NOLOCK)` hints for read queries
  - Increased command timeouts (120+ seconds)
  - Pagination/TOP N limits

---

## 2. Data Quality Issues

### ⚠️ Future Service Dates
Sample claims showed **impossible future dates**:
- 2087-11-13
- 2054-04-20
- 2046-01-11
- 2045-06-15
- 2044-03-15
- 2039-06-21
- 2036-03-30
- 2033-11-30
- 2033-02-23
- 2032-06-06

**Root Cause:** Likely data entry errors (typos in year)

**ML Impact:**
- Must filter: `WHERE ServiceDate <= GETDATE()` AND `ServiceDate >= '2000-01-01'`
- Could affect time-based features
- May indicate other data quality issues

### Missing Patient Names
Some claims have NULL patient first/last names in the sample.

### Missing TransNum
All sampled claims had NULL `TransNum` (external transaction number).

---

## 3. Sample Claim Structure

**Example Claim:** ClaimId 3066796
```
Service Date: 2087-11-13 (BAD DATA)
Company: 0001353
Office: TBD
Patient: ANNECHLOE MICHAUD
Carrier: DAVIS VISION
Plan: Unknown
Line Items: 1
Total AR: $40.00
```

**Carriers Observed:**
- DAVIS VISION
- PREMIER EYE CARE OF FLORIDA
- NVA
- EYEMED
- BLUE CROSS BLUE SHIELD OF TENNESSEE
- VETERANS ADMINISTRATION
- SPECTERA (OPTUMHEALTH VISION)
- VSP

**AR Range:** $1.00 to $240.93 in sample

---

## 4. Query Performance

### ✅ **Fast Queries** (< 1 second)
- System catalog row counts (`sys.partitions`)
- `TOP 10` with `ORDER BY ClaimId DESC` (uses clustered index)

### ⏱️ **Moderate Queries** (5-30 seconds)
- Sample claims with joins (TOP 10-100)
- Claims filtered by recent date range (last 6 months)

### ❌ **Slow/Timeout Queries** (> 30 seconds)
- Full table GROUP BY on 100M+ row tables
- COUNT(*) without WHERE clauses
- Aggregates on BillingTransaction (282M rows!)
- JOIN across multiple large tables without date filters

---

## 5. ML Framework Implications

### Required Query Patterns

**1. ALWAYS Use Date Filters:**
```sql
WHERE bc.ServiceDate >= DATEADD(YEAR, -1, GETDATE())
  AND bc.ServiceDate <= GETDATE()  -- Exclude future dates!
```

**2. Use NOLOCK for Read-Only Analytics:**
```sql
FROM BillingClaim bc WITH (NOLOCK)
```

**3. Increase Timeouts:**
```csharp
commandTimeout: 120  // 2 minutes minimum
```

**4. Use Pagination:**
```sql
SELECT TOP 5000  -- Reasonable page size
```

**5. Leverage Indexes:**
- ClaimId (clustered index on most tables)
- ServiceDate (likely indexed on BillingClaim)
- LineItemId
- TransactionDate

### Feature Engineering Strategy

**✅ DO:**
- Sample recent data (last 1-2 years)
- Use `BillingLineItemCurrentAR` for fast AR lookups
- Query `BillingClaimData WHERE IsCurrent = 1` only
- Use TOP N for model training data
- Batch process with date ranges

**❌ DON'T:**
- Query full history without date filters
- Use COUNT(*) on 100M+ tables
- Join all large tables at once
- Ignore `IsCurrent` filter

---

## 6. Recommended Next Steps

### Phase 1: Targeted Data Extraction
1. **Define date range:** Last 12-24 months of clean data
2. **Sample strategy:** Random sample or stratified by carrier
3. **Data quality filters:**
   ```sql
   WHERE ServiceDate BETWEEN '2020-01-01' AND GETDATE()
     AND ServiceDate <= GETDATE()
     AND bcd.IsCurrent = 1
     AND bld.IsCurrent = 1
   ```

### Phase 2: Feature Tables
Create materialized feature tables for ML:
- **ClaimFeatures** - Pre-computed claim-level features
- **CarrierStats** - Aggregated carrier performance
- **OfficeStats** - Office collection metrics
- **ProcedureCodeStats** - Procedure frequency and AR patterns

### Phase 3: Incremental Processing
- Process data in monthly chunks
- Store results in analysis tables
- Update incrementally rather than full scans

---

## 7. Storage Estimates

**Raw Database Size:** ~500 GB (estimated based on row counts)

**For ML Training:**
- **1 year of data:** ~30-40 GB
- **Feature table:** ~5-10 GB
- **Model training set:** 100K-1M claims (manageable)

---

## 8. Business Logic Confirmed

### IsCurrent Filter
- **CRITICAL:** BillingClaimData and BillingLineDetails are versioned
- **ALWAYS** filter: `WHERE IsCurrent = 1`
- Multiple historical versions exist per claim/line item

### AR Calculation
- **Current snapshot:** `BillingLineItemCurrentAR` table
- **Full history:** `BillingTransaction` table
- **Formula:** `TotalAR = ABS(InsAR) + ABS(PatAR)`

### Workflow States
- Claims have multiple line items
- Each line item has a `CurrentState` (workflow status)
- States include: 'On Hold', 'Submitted', 'Paid', 'Cancelled', 'Void'

---

## 9. Production System Insights

### Architecture
- **Hybrid ORM:** NHibernate + Dapper
- **Read replicas:** Likely uses read-only sessions for reports
- **Batch processing:** XifBatchID for grouping claims
- **Workflow engine:** WFEvent/WFActivity tables track state changes

### Performance Optimizations in Production
- Row-level locking for writes
- NOLOCK hints for reads
- Pagination with ROW_NUMBER()
- Indexed views (likely)
- Partitioning (possibly on ServiceDate)

---

## 10. Conclusion

**Database:** Production-scale with 35M+ claims and 282M+ transactions

**Data Quality:** Generally good but with notable issues (future dates, missing fields)

**Query Strategy:** MUST use date filters, NOLOCK, timeouts, and pagination for all ML queries

**ML Readiness:** 
- ✅ Schema well understood
- ✅ Production patterns documented
- ✅ Sample data accessible
- ⚠️ Need data quality filters
- ⚠️ Need feature materialization strategy

**Recommendation:** Proceed with targeted feature extraction for last 12 months, focusing on claims with valid service dates and complete data.
