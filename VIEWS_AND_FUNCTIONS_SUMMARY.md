# Views and Functions Analysis - blink_copy Database

## 📊 Summary Statistics

- **Total Views**: 210
- **Total Functions**: 20
- **Billing/Claims Related Views**: 67
- **Billing/Claims Related Functions**: 3

## 🔑 Key Findings

### 1. **Views are the Primary Query Pattern**
The database has **67 views** related to billing and claims - this is where the business logic lives!

### 2. **View Naming Patterns**

#### GB_* Views (GreenBean Reports?)
These appear to be pre-built reports/dashboards:
- `GB_BillingTransaction` - Transaction summaries
- `GB_BillingTransactionByLineItem` - Line item level transactions
- `GB_ClaimCarrierPayments` - Payment tracking by carrier
- `GB_ClaimBalanceAging` - AR aging analysis
- `GB_ClaimBillingSummary` - Billing summaries
- `GB_ClaimCollection` - Collection statistics
- `GB_DailySummaryExpanded` - Daily operational summaries

#### V_* Views (Standard Views)
Core business views:
- `V_BillingClaims` - Main claims view
- `V_BillingClaimsStatistic` - Claims statistics
- `V_BillingOrderReceivable` - AR by order
- `V_ClaimSummary` - Claim aggregations
- `V_TransactionDetail` - Detailed transactions
- `V_GetBillingPayments` - Payment details
- `V_LineItemInsAR` - Insurance AR by line item
- `V_GLBillingTransaction` - GL integration

#### LOGI_* Views (BI Tool Integration)
Likely for LogiAnalytics or similar BI tool:
- `LOGI_BillingClaimAging`
- `LOGI_BillingClaimStates`

### 3. **Table-Valued Functions**
Three key functions for patient transactions:
- `GetPatientBillingTransaction` - Patient billing history
- `GetPatientPaymentTransaction` - Patient payment history  
- `GetPatientPosTransaction` - Point of sale transactions

## 💡 What This Means for Your ML Framework

### Views to Leverage

#### For Payment Prediction:
```sql
-- Use these views as templates for your queries
V_BillingClaims              -- Main claim structure
V_ClaimSummary               -- Aggregated claim data
V_GetBillingPayments         -- Actual payment patterns
GB_ClaimCarrierPayments      -- Carrier-specific payment behavior
```

#### For AR Analysis:
```sql
V_BillingOrderReceivable     -- Current AR balances
V_LineItemInsAR              -- Line item level AR
GB_ClaimBalanceAging         -- Aging buckets
```

#### For Collection Rate Analysis:
```sql
GB_ClaimCollection           -- Collection statistics
GB_ClaimCollectionTotals     -- Aggregated collections
```

### Pattern to Follow

Based on view existence, the application architecture is:
```
Application Code (C#/.NET)
    ↓
Views (Business Logic Layer)
    ↓
Base Tables (BillingTransaction, BillingClaimLineItem, etc.)
```

## 🎯 Recommendations for ML Framework

### 1. **Study These Key Views**
Query the definitions of these views to understand business logic:
- `V_BillingClaims` - How claims are presented
- `V_ClaimSummary` - How aggregations are calculated
- `V_GetBillingPayments` - Payment logic
- `GB_BillingTransactionByLineItem` - Transaction rollups

### 2. **Use View Patterns in Accessors**
Instead of writing complex joins from scratch, replicate the patterns found in views.

### 3. **Functions for Patient Context**
Use the three patient transaction functions when you need historical payment behavior:
```sql
-- Example usage
SELECT * FROM GetPatientBillingTransaction(@PatientId, @StartDate, @EndDate)
SELECT * FROM GetPatientPaymentTransaction(@PatientId, @StartDate, @EndDate)
```

### 4. **GL Integration Points**
Several GL (General Ledger) views indicate financial reporting integration:
- `V_GLBillingTransaction`
- `V_GLBillingTransactionDetail`
- `V_GLSummaryAccount`

## 📋 High-Priority Views to Analyze

### For ML Training Data:
1. **V_ClaimSummary** - Aggregated claim metrics
2. **V_GetBillingPayments** - Actual payment patterns
3. **V_BillingClaims** - Complete claim structure
4. **GB_ClaimCarrierPayments** - Carrier payment behavior
5. **V_LineItemInsAR** - Current AR by line item

### For Feature Engineering:
1. **GB_ClaimBalanceAging** - Create aging features
2. **GB_ClaimCollection** - Collection rate features
3. **V_TransactionDetail** - Transaction patterns
4. **GB_BillingTransactionByLineItem** - Line item history

### For Validation:
1. **GB_ClaimBillingSummary** - Validate billing totals
2. **GB_ClaimBillingTotals** - Cross-check aggregations
3. **V_BillingClaimsStatistic** - Statistical validation

## 🔍 Next Steps

1. **Query View Definitions** - Get the SQL for key views to understand join patterns
2. **Create Accessor Methods** - Implement methods that query these views directly
3. **Build Feature Extractors** - Use view logic for ML feature engineering
4. **Integrate Functions** - Add patient transaction function support to framework

## 💾 View Categories

### Reporting/Analytics (GB_* prefix): 38 views
- Daily summaries
- Aging reports
- Payment tracking
- Collection analysis

### Core Business (V_* prefix): 27 views
- Claims processing
- Transaction management
- AR tracking
- GL integration

### BI/External (LOGI_* prefix): 2 views
- Business intelligence tool integration

---

**Key Insight**: The database follows a **View-Oriented Architecture** where business logic is encapsulated in views rather than stored procedures. Your ML framework should query these views to leverage existing business rules and ensure data consistency with the production application.
