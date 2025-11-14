# Claims Database Relationships

## 🔑 Core Table Structure (Based on Your SQL Query)

```
BillingTransaction (PAYMENTS & AR)
    ├─ TransId (PK)
    ├─ LineItemId (FK) ────────┐
    ├─ TransactionDate         │
    ├─ InsAR / PatAR          │
    └─ InsDeltaAR / PatDeltaAR│  (ACTUAL PAYMENTS!)
                               │
                               ▼
BillingClaimLineItem (LINE ITEMS)
    ├─ LineItemId (PK) ◄───────┘
    ├─ ClaimId (FK) ───────────┐
    ├─ Allowance               │
    ├─ Copay                   │
    ├─ InsuranceDiscount       │
    ├─ Retail                  │
    └─ PaidAmount              │
                               │
                               ▼
BillingClaimData (CLAIM DETAILS)
    ├─ ClaimId (PK) ◄──────────┘
    ├─ OfficeNum
    ├─ CarrierId
    ├─ CarrierName
    └─ IsCurrent (filter!)

BillingClaim (CLAIM HEADER)
    ├─ ClaimId (PK)
    ├─ ServiceDate
    ├─ ClaimDate
    └─ BillingDate
```

## 💡 Key Insights from Your Query

### 1. **BillingTransaction is Critical!**
- Contains **actual payment data** via `InsDeltaAR` and `PatDeltaAR`
- `InsDeltaAR` < 0 = Insurance payment received
- `PatDeltaAR` < 0 = Patient payment received
- `InsAR` = Current insurance accounts receivable balance
- `PatAR` = Current patient accounts receivable balance

### 2. **Important Filters**
- `IsVoid = 0` - Exclude voided transactions
- `IsCurrent = 1` - Current version of claim data (history tracking!)
- `TransactionDate > '2023-05-01'` - Recent transactions

### 3. **Item Type Tracking**
- `itemtype` table describes what was billed
- `InsItemTypeId` links line items to item types
- `ItemDescription` provides human-readable names

## 📊 What This Means for ML

### Before (Original Framework):
- ❌ Only had static claim amounts (Allowance, Copay)
- ❌ No actual payment tracking
- ❌ No AR (Accounts Receivable) data
- ❌ No transaction history

### After (Updated Framework):
- ✅ Track actual payments via `InsDeltaAR` / `PatDeltaAR`
- ✅ Calculate collection rates (payments vs billed)
- ✅ Analyze payment timing (TransactionDate vs BilledDate)
- ✅ Predict payment likelihood based on AR patterns
- ✅ Identify slow-paying patterns by office/carrier

## 🎯 New ML Capabilities

### 1. **Payment Prediction (Enhanced)**
Train on actual payments instead of just billed amounts:
```sql
-- Instead of just Allowance + Copay
-- Use actual payments from transactions
SUM(ABS(InsDeltaAR) + ABS(PatDeltaAR)) as ActualPayments
```

### 2. **Collection Rate Analysis**
```sql
-- Calculate collection efficiency
(SUM(ABS(InsDeltaAR)) / SUM(Allowance)) * 100 as InsCollectionRate
(SUM(ABS(PatDeltaAR)) / SUM(Copay)) * 100 as PatCollectionRate
```

### 3. **Payment Timing Prediction**
```sql
-- Days to payment
DATEDIFF(day, BilledDate, TransactionDate) as DaysToPayment
```

### 4. **AR Risk Scoring**
High AR balances indicate payment issues:
```sql
-- Current AR vs Historical
InsAR > (AVG(InsAR) + 2*STDDEV(InsAR)) -- High risk
```

## 🔍 Sample Queries

### Get Payment Performance by Office
```sql
SELECT 
    OfficeNum,
    COUNT(*) AS TotalTransactions,
    SUM(ABS(InsDeltaAR)) AS InsPayments,
    SUM(ABS(PatDeltaAR)) AS PatPayments,
    SUM(Allowance) AS TotalBilled,
    (SUM(ABS(InsDeltaAR)) / SUM(Allowance)) * 100 AS CollectionRate
FROM BillingTransaction bt
JOIN BillingClaimLineItem bcli ON bt.LineItemId = bcli.LineItemId
JOIN BillingClaimData bcd ON bcli.ClaimId = bcd.ClaimId
WHERE bt.IsVoid = 0 AND bcd.IsCurrent = 1
GROUP BY OfficeNum
ORDER BY CollectionRate DESC
```

### Find Slow-Paying Claims
```sql
SELECT 
    bcli.ClaimId,
    bcli.BilledDate,
    bt.TransactionDate,
    DATEDIFF(day, bcli.BilledDate, bt.TransactionDate) AS DaysToPayment,
    bt.InsDeltaAR,
    bcd.CarrierName
FROM BillingTransaction bt
JOIN BillingClaimLineItem bcli ON bt.LineItemId = bcli.LineItemId
JOIN BillingClaimData bcd ON bcli.ClaimId = bcd.ClaimId
WHERE bt.IsVoid = 0 
  AND bt.InsDeltaAR < 0  -- Payment received
  AND DATEDIFF(day, bcli.BilledDate, bt.TransactionDate) > 60
ORDER BY DaysToPayment DESC
```

## 📁 Updated Framework Structure

```
ClaimsMLFramework/
├── Domain/Models/
│   ├── BillingTransaction.cs     ← NEW! Payment tracking
│   ├── ClaimInfo.cs               ← Existing
│   ├── ClaimLineItem.cs           ← Existing
│   └── ClaimPayment.cs            ← Existing
│
└── Infrastructure/Accessors/
    ├── BillingTransactionAccessor.cs  ← NEW! Payment queries
    ├── ClaimInfoAccessor.cs           ← Existing
    └── ClaimServiceAccessor.cs        ← Existing
```

## 🚀 Next Steps

1. **Update Analysis Engines** to use BillingTransaction data
2. **Create Payment Timing Engine** for days-to-payment predictions
3. **Build Collection Rate Engine** for office performance
4. **Add AR Risk Scoring** to identify problem claims early
5. **Train Payment Likelihood Model** using transaction patterns

## 💾 Database Statistics (blink_copy)

- **BillingTransaction**: Unknown (not queried yet - need to check!)
- **BillingClaimLineItem**: 113,915,589 rows
- **BillingClaimData**: 43,130,609 rows
- **BillingClaim**: 35,321,307 rows

---

**Key Takeaway**: The original framework was missing the most important table - **BillingTransaction** contains the actual payment data needed for accurate ML predictions!
