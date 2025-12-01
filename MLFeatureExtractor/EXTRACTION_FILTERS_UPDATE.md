# Data Extraction Filter Updates

## Summary
Updated all data extraction scripts to filter for **Fully Paid** claims and line items with **IsCurrent = 1**.

## Changes Applied

### Filter Criteria (Now Applied to All Extraction Scripts)

All extraction queries now include these filters:

```sql
WHERE ...
    AND bcd.IsCurrent = 1              -- ✅ Already present
    AND bld.IsCurrent = 1              -- ✅ Already present
    AND bc.CurrentState = 'Fully Paid' -- ✨ NEW
    AND li.CurrentState = 'Fully Paid' -- ✨ NEW
```

### Updated Files

1. **`extract_carriers_2024_2025.py`**
   - Added `bc.CurrentState = 'Fully Paid'` (line 115)
   - Added `li.CurrentState = 'Fully Paid'` (line 116)
   - Purpose: Carrier-specific data extraction for 2024-2025

2. **`extract_item_level_features.py`**
   - Added `bc.CurrentState = 'Fully Paid'` (line 106)
   - Added `li.CurrentState = 'Fully Paid'` (line 107)
   - Purpose: Item-level feature extraction for ML training

3. **`extract_ml_features.py`**
   - Added `bc.CurrentState = 'Fully Paid'` (line 157)
   - Added `li.CurrentState = 'Fully Paid'` (line 158)
   - Purpose: General ML feature extraction

4. **`extract_by_carrier.py`**
   - **Query 1 (Carrier Stats):**
     - Added `bc.CurrentState = 'Fully Paid'` (line 70)
     - Added `li.CurrentState = 'Fully Paid'` (line 71)
   - **Query 2 (Carrier Data):**
     - Added `bc.CurrentState = 'Fully Paid'` (line 138)
     - Added `li.CurrentState = 'Fully Paid'` (line 139)
   - Purpose: Carrier-specific data extraction with statistics

## Impact

### ✅ Benefits
- **Data Quality:** Only includes fully settled claims with complete payment information
- **Consistency:** All IsCurrent flags ensure we use the latest version of claim data
- **Accuracy:** Models will be trained on finalized claim outcomes, not partial payments

### ⚠️ Considerations
- **Data Volume:** May reduce the number of extracted claims (only fully paid claims included)
- **Recency:** Excludes recently submitted claims that haven't been fully paid yet
- **Re-extraction Required:** Need to re-run extraction scripts to rebuild datasets with new filters

## Next Steps

### 1. Re-extract Data
Run the extraction scripts to rebuild datasets:

```bash
cd /Users/daviwa2@vsp.com/Claims\ Assistant/MLFeatureExtractor

# Extract carrier-specific data (2024-2025)
python3 extract_carriers_2024_2025.py

# Extract item-level features
python3 extract_item_level_features.py
```

### 2. Retrain Models
After re-extraction, retrain carrier-specific models:

```bash
cd /Users/daviwa2@vsp.com/Claims\ Assistant/MLModelTraining

# Train all carrier models with new data
python3 train_carrier_specific_models.py
```

### 3. Validate Results
- Compare claim counts before/after filter changes
- Verify model performance improves with higher quality data
- Check that all carriers still have sufficient training data (>1000 claims)

## Database Schema Reference

### Tables
- **BillingClaim** (`bc`)
  - `CurrentState`: Claim payment status ('Fully Paid', 'Partially Paid', etc.)
  
- **BillingClaimData** (`bcd`)
  - `IsCurrent`: Flag for most recent version of claim data (0/1)
  
- **BillingClaimLineItem** (`li`)
  - `CurrentState`: Line item payment status ('Fully Paid', 'Partially Paid', etc.)
  
- **BillingLineDetails** (`bld`)
  - `IsCurrent`: Flag for most recent version of line item details (0/1)

## Testing

To verify the filters are working:

```python
import pymssql
import pandas as pd

# Test query
query = """
SELECT 
    bc.CurrentState AS ClaimState,
    li.CurrentState AS LineItemState,
    COUNT(*) AS Count
FROM BillingClaim bc
INNER JOIN BillingClaimData bcd ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
INNER JOIN BillingClaimLineItem li ON li.ClaimId = bc.ClaimId
WHERE bc.ServiceDate >= '2024-01-01'
GROUP BY bc.CurrentState, li.CurrentState
ORDER BY Count DESC
"""

# Should show only 'Fully Paid' entries after applying filters
```

## Documentation Updated
- Date: 2025-11-25
- Updated By: AI Assistant
- Approved By: User (daviwa2@vsp.com)
