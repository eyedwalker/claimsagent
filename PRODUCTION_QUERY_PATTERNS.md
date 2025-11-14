# Production Query Patterns & Business Logic

## Source
**ClaimRepository.cs** - Legacy NHibernate repository from production Eyefinity system

---

## 🔴 CRITICAL: IsCurrent Filter Rules

**MANDATORY Filters:**
```sql
-- BillingClaimData - ALWAYS include
WHERE bcd.IsCurrent = 1

-- BillingLineDetails - ALWAYS include  
WHERE bld.IsCurrent = 1
```

**Why:** Both tables maintain version history. Multiple rows exist per entity, but only ONE has `IsCurrent = 1`.

---

## Table Relationships

### Core Claim Structure
```
BillingClaim (ClaimId)
    ├─ BillingClaimData (ClaimId, IsCurrent=1) ← Version controlled
    ├─ BillingClaimLineItem (ClaimId) ← Multiple per claim
    │   ├─ BillingLineDetails (LineItemId, IsCurrent=1) ← Version controlled
    │   └─ BillingLineItemCurrentAR (LineItemId) ← Current AR snapshot
    └─ BillingClaimOrders (ClaimId, OrderNum) ← Junction table
```

### Workflow System
```
BillingClaimLineItem.WorkflowInstanceId
    └─ WFActivity (WFInstanceId)
        └─ WFEvent (ID)
            ├─ EventName ('On Hold', 'Submitted', etc.)
            └─ Note (Reason for status change)
```

---

## Key Fields Reference

### BillingClaim
| Field | Type | Purpose |
|-------|------|---------|
| `ClaimId` | int | Primary key |
| `ExternalClaimNum` | string | External claim identifier (NULL = not yet submitted) |
| `CompanyID` | string | Company/practice identifier |
| `ServiceDate` | DateTime | Date of service |
| `BillingModeID` | int | Billing mode (paper/electronic) |
| `PrimaryFlag` | string | 'P' = Primary insurance, 'S' = Secondary |
| `PatientId` | int | Patient identifier |
| `PatientInsuranceId` | int | Patient insurance record |

### BillingClaimLineItem
| Field | Type | Purpose |
|-------|------|---------|
| `LineItemId` | int | Primary key |
| `ClaimId` | int | Foreign key to claim |
| `OrderNum` | int | Foreign key to order |
| `CurrentState` | string | Workflow state ('On Hold', 'Submitted', 'Paid', etc.) |
| `WorkflowInstanceId` | int | Links to workflow engine |

### BillingLineDetails (IsCurrent = 1)
| Field | Type | Purpose |
|-------|------|---------|
| `LineDetailId` | int | Primary key |
| `LineItemId` | int | Foreign key to line item |
| `ProcedureCode` | string | CPT/HCPCS code (can be empty!) |
| `IsCurrent` | bit | **ALWAYS filter = 1** |
| `ModifierCode1-4` | string | Procedure modifiers |

### BillingClaimOrders (Junction Table)
| Field | Type | Purpose |
|-------|------|---------|
| `ClaimID` | int | Foreign key to claim |
| `OrderNum` | int | Foreign key to order |

---

## Production Query Patterns

### 1. Find Claims by Carrier & Status
```sql
-- Line 84-99 from ClaimRepository
SELECT DISTINCT bc.ClaimId 
FROM BillingClaim bc 
INNER JOIN BillingClaimLineItem bcl ON bcl.ClaimId = bc.ClaimId
INNER JOIN BillingClaimData bcd ON bcd.ClaimId = bc.ClaimId 
    AND bcd.IsCurrent = 1  -- ⚠️ CRITICAL
    AND bcd.CarrierId = @carrierId
WHERE bc.CompanyID = @companyId 
  AND bcl.CurrentState = @currentState
  AND bc.BillingModeID = @billingModeId
  AND bc.ExternalClaimNum IS NULL  -- Not yet submitted
ORDER BY bc.ClaimId
```

### 2. Check if Order Has Claims
```sql
-- Line 50-57 from ClaimRepository
SELECT COUNT(*) 
FROM BillingClaimOrders bco 
INNER JOIN BillingClaimLineItem bcl ON bcl.ClaimId = bco.ClaimID
WHERE bco.OrderNum = @orderID
```

### 3. Get Claim Status for Order
```sql
-- Line 61-66 from ClaimRepository
SELECT DISTINCT LineItemId AS ID, ClaimId, CurrentState 
FROM BillingClaimLineItem 
WHERE OrderNum = @orderNum
```

### 4. Find On Hold Claims (Complex)
```sql
-- Line 68-95 from ClaimRepository
-- Find claims automatically on hold until delivery
WITH LastHoldEventId AS (
    SELECT wa.WFInstanceId, MAX(we.ID) AS LastHoldEventId
    FROM WFActivity wa
    JOIN WFEvent we ON we.ID = wa.WFEventId
    WHERE we.EventName = 'On Hold'
    GROUP BY wa.WFInstanceId
),
LastHoldEventNote AS (
    SELECT lh.*, we.Note 
    FROM LastHoldEventId lh
    JOIN WFEvent we ON we.ID = lh.LastHoldEventId
)
SELECT DISTINCT li.ClaimId
FROM BillingClaimLineItem li 
JOIN LastHoldEventNote ln ON ln.WFInstanceId = li.WorkflowInstanceId
WHERE li.CurrentState = 'On Hold'
  AND ln.Note LIKE '%Claim Status has automatically been set to On Hold until delivery.%'
```

### 5. Count Missing Procedure Codes
```sql
-- Line 136-141 from ClaimRepository
SELECT COUNT(*) 
FROM BillingLineDetails bld 
INNER JOIN BillingClaimLineItem bcl ON bcl.LineItemId = bld.LineItemId 
WHERE bld.IsCurrent = 1  -- ⚠️ CRITICAL
  AND bcl.ClaimId = @claimId
  AND bcl.CurrentState NOT IN ('Cancelled', 'Void')
  AND LEN(bld.ProcedureCode) = 0
```

### 6. Advanced Search with Multiple Filters
```sql
-- Line 160-215 from ClaimRepository
SELECT DISTINCT bc.ClaimId 
FROM BillingClaim bc
INNER JOIN BillingClaimData bcd ON bcd.ClaimId = bc.ClaimId 
    AND bcd.IsCurrent = 1  -- ⚠️ CRITICAL
INNER JOIN BillingClaimLineItem bcl ON bcl.ClaimId = bc.ClaimId
WHERE bc.CompanyId = @companyId 
  AND bc.BillingModeId = @billingModeId
  AND bc.ServiceDate >= @fromServiceDate
  AND bc.ServiceDate <= @toServiceDate
  AND bcd.CarrierId = @carrierId
  AND bcl.CurrentState = @currentState
  AND bcd.RenderingProviderFirstName IN (
      SELECT firstName FROM Employee WHERE employee IN (@providerId)
  )
  AND bcd.RenderingProviderLastName IN (
      SELECT lastName FROM Employee WHERE employee IN (@providerId)
  )
ORDER BY bc.ClaimId
```

---

## Business Logic Insights

### Line Item States
- **'On Hold'** - Claim paused, check WFEvent.Note for reason
- **'Submitted'** - Sent to carrier
- **'Paid'** - Payment received
- **'Cancelled'** - Cancelled line item (exclude from billing)
- **'Void'** - Voided line item (exclude from billing)
- **'Ready to Bill'** - Ready for submission

### Validation Rules
1. **Procedure Code Required** - Line items must have procedure codes (unless Cancelled/Void)
2. **IsCurrent Filter** - Always required on versioned tables
3. **ExternalClaimNum NULL** - Indicates claim not yet submitted
4. **PrimaryFlag** - 'P' for primary, used to identify primary claims

### Provider Linking
- Provider names stored in BillingClaimData (RenderingProviderFirstName, RenderingProviderLastName)
- Provider IDs link to Employee table
- Used for filtering claims by provider

---

## ML Framework Implications

### 1. Feature Engineering
```csharp
// CurrentState as categorical feature
- Group by state to analyze payment patterns
- Calculate state transition times
- Identify "stuck" claims (long time in one state)

// Procedure code validation
- Track missing procedure codes as data quality metric
- Correlate with claim rejection rates
```

### 2. Query Optimization
```csharp
// ALWAYS include IsCurrent filter
WHERE bcd.IsCurrent = 1 AND bld.IsCurrent = 1

// Use BillingClaimOrders for order-claim linking
// Use BillingLineItemCurrentAR for fast AR queries
// Use BillingTransaction for historical analysis
```

### 3. Workflow Analysis
```csharp
// Track workflow events via WFEvent/WFActivity
- Calculate average time in each state
- Identify bottlenecks (high On Hold duration)
- Predict likelihood of claim going On Hold
```

---

## Best Practices

### ✅ DO
- Always filter `IsCurrent = 1` on BillingClaimData and BillingLineDetails
- Check `CurrentState NOT IN ('Cancelled', 'Void')` for active line items
- Use `ExternalClaimNum IS NULL` to find unsubmitted claims
- Join to BillingLineItemCurrentAR for fast AR lookups
- Use BillingClaimOrders to link claims to orders

### ❌ DON'T
- Query BillingClaimData without `IsCurrent = 1`
- Query BillingLineDetails without `IsCurrent = 1`
- Include Cancelled/Void line items in financial calculations
- Scan BillingTransaction for current AR (use BillingLineItemCurrentAR instead)

---

## Tables Summary

| Table | Purpose | Key Filter |
|-------|---------|-----------|
| `BillingClaim` | Main claim header | - |
| `BillingClaimData` | Claim detail (versioned) | `IsCurrent = 1` ⚠️ |
| `BillingClaimLineItem` | Line items | `CurrentState NOT IN ('Cancelled', 'Void')` |
| `BillingLineDetails` | Line item details (versioned) | `IsCurrent = 1` ⚠️ |
| `BillingLineItemCurrentAR` | Current AR snapshot | - |
| `BillingTransaction` | Transaction history | - |
| `BillingClaimOrders` | Claim-Order junction | - |
| `WFActivity` | Workflow activities | - |
| `WFEvent` | Workflow events | - |
| `Employee` | Provider information | - |

---

## Next Steps for ML Framework

1. ✅ Models created: BillingLineDetails, BillingClaimLineItem
2. ⏳ Create accessor for BillingClaimLineItem queries
3. ⏳ Add workflow state analysis queries
4. ⏳ Implement validation queries (missing proc codes, etc.)
5. ⏳ Build state transition tracking for ML features
