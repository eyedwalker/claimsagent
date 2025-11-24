# 🤖 ML Model Training & Data Guide

## 📊 **Where is the Data?**

### **1. Source Data (SQL Server)**
Your training data comes from the **ClaimsDB** SQL Server database:
- **Table**: `HistoricalClaims` (via Entity Framework)
- **Location**: Connection string in `appsettings.json`

### **2. Feature Extraction (C# → CSV)**
**Path**: `/ClaimsFeatureExtractor/`
- **Program**: `Program.cs` - Extracts features from SQL Server
- **Output**: `/ClaimsFeatureExtractor/output/`
  - `line_item_features.csv` - Individual claim line items
  - `carrier_plan_stats.csv` - Aggregated carrier/plan statistics

**Run extraction:**
```bash
cd ClaimsFeatureExtractor
dotnet run
```

### **3. ML Training (Python)**
**Path**: `/MLModelTraining/`
- **Training Script**: `train_payment_models.py`
- **Prediction Service**: `ml_prediction_service.py`
- **Models Output**: `/MLModelTraining/models/`

**Run training:**
```bash
cd MLModelTraining
python train_payment_models.py
```

---

## 🔍 **Current ML Architecture**

### **Models Trained:**
1. **XGBoost** (Primary)
   - `xgb_insurance.pkl` - Predicts insurance payment
   - `xgb_patient.pkl` - Predicts patient payment
   
2. **Random Forest** (Backup)
   - `rf_insurance.pkl` - Alternative insurance model
   - `rf_patient.pkl` - Alternative patient model

### **Supporting Files:**
- `label_encoders.pkl` - Encodes categorical features (Carrier, Procedure Code, etc.)
- `scaler.pkl` - Normalizes numerical features
- `feature_config.json` - Defines which features are used

---

## 📈 **Features Used for Prediction**

### **Categorical Features** (Label Encoded):
1. **CarrierName** - Insurance carrier (VSP, EyeMed, etc.)
2. **ProcedureCode** - Service code (V2020, V2100, etc.)
3. **PatientSex** - M/F/U
4. **AgeGroup** - Binned age ranges

### **Numerical Features**:
1. **PatientAge** - Actual age
2. **ServiceDayOfWeek** - 0-6 (Mon-Sun)
3. **ServiceMonth** - 1-12
4. **YearsSince2020** - Temporal trend
5. **HasAdjustment** - 0/1 if claim had adjustments
6. **IsWeekend** - 0/1
7. **IsQ4** - 0/1 (Oct-Dec)

### **Statistical Features** (From historical data):
8. **AvgFinalInsPayment** - Average insurance payment for this carrier/plan/procedure
9. **AvgFinalPatPayment** - Average patient payment
10. **AvgPaymentRate** - Historical payment rate (ins/(ins+pat))
11. **StdDevInsPayment** - Variance in insurance payments
12. **OutstandingRate** - % of unpaid claims

---

## 🎯 **How to View Your Training Data**

### **Option 1: Database Query (Recommended)**
```sql
-- Connect to ClaimsDB in SQL Server Management Studio
SELECT TOP 1000
    c.ClaimExternalId,
    c.CarrierName,
    c.PlanName,
    c.ProcedureCode,
    c.ServiceDate,
    c.PatientAge,
    c.FinalInsPayment,
    c.FinalPatPayment,
    (c.FinalInsPayment + c.FinalPatPayment) as TotalPayment,
    CASE 
        WHEN (c.FinalInsPayment + c.FinalPatPayment) > 0 
        THEN c.FinalInsPayment / (c.FinalInsPayment + c.FinalPatPayment) 
        ELSE 0 
    END as PaymentRate
FROM HistoricalClaims c
WHERE c.ProcedureCode IN ('V2020', 'V2100', 'V2781', 'V2784')
ORDER BY c.ServiceDate DESC;
```

### **Option 2: Extract to CSV**
```bash
cd ClaimsFeatureExtractor
dotnet run

# Output files created in ./output/:
# - line_item_features.csv (detailed features)
# - carrier_plan_stats.csv (aggregated stats)
```

### **Option 3: View Extracted CSV in Excel/Python**
```python
import pandas as pd

# Load the extracted features
df = pd.read_csv('ClaimsFeatureExtractor/output/line_item_features.csv')

# View summary
print(df.info())
print(df.describe())

# View by carrier/procedure
print(df.groupby(['CarrierName', 'ProcedureCode'])['FinalInsPayment'].agg(['mean', 'count']))
```

---

## 📊 **Analyzing Model Performance**

### **Check Training Results:**
```bash
cat MLModelTraining/results/model_results.csv
```

This shows:
- **MAE** (Mean Absolute Error) - Average $ difference
- **RMSE** (Root Mean Squared Error) - Penalty for large errors
- **R²** (R-squared) - How well model explains variance (0-1, higher is better)

### **Example Output:**
```
Model,Target,MAE,RMSE,R2
XGBoost,Insurance,15.23,28.45,0.87
XGBoost,Patient,8.12,14.33,0.82
```

**Good R² scores:**
- ≥ 0.90 = Excellent
- 0.80-0.89 = Good
- 0.70-0.79 = Fair
- < 0.70 = Needs improvement

---

## 🚀 **How to Improve Prediction Accuracy**

### **1. Add More Training Data**
```csharp
// In ClaimsFeatureExtractor/Program.cs
// Modify date filter to include more history
var claims = await context.HistoricalClaims
    .Where(c => c.ServiceDate >= DateTime.Now.AddYears(-5)) // Increase from -2 to -5
    .ToListAsync();
```

### **2. Add New Features**

**Example: Add Lens Type Feature**
```csharp
// In ClaimsFeatureExtractor - Add to feature extraction:
LensType = claim.ProcedureCode switch
{
    "V2100" => "SingleVision",
    "V2200" => "Bifocal",
    "V2781" => "Progressive",
    _ => "Other"
}
```

Then update `feature_config.json`:
```json
{
  "categorical_features": [
    "CarrierName",
    "ProcedureCode",
    "LensType",  // NEW
    "PatientSex",
    "AgeGroup"
  ]
}
```

### **3. Tune Hyperparameters**

In `train_payment_models.py`:
```python
# Current XGBoost params
xgb_params = {
    'n_estimators': 100,      # Try: 200, 300
    'max_depth': 6,           # Try: 8, 10
    'learning_rate': 0.1,     # Try: 0.05, 0.01
    'subsample': 0.8,
    'colsample_bytree': 0.8
}

# Train with more trees
xgb_model = xgb.XGBRegressor(
    n_estimators=300,  # Increase
    max_depth=8,       # Increase
    learning_rate=0.05 # Decrease for stability
)
```

### **4. Add Carrier-Specific Models**

Instead of one model for all carriers, train separate models:
```python
# Train separate model for VSP
df_vsp = df_clean[df_clean['CarrierName'] == 'VSP']
xgb_vsp = train_model(df_vsp)
save_model('models/xgb_insurance_vsp.pkl', xgb_vsp)

# Do same for EyeMed, Spectera, etc.
```

### **5. Add Ensemble Models**

Combine multiple models:
```python
# Weighted average of predictions
pred_xgb = xgb_model.predict(X)
pred_rf = rf_model.predict(X)
final_pred = 0.7 * pred_xgb + 0.3 * pred_rf  # Weight XGBoost higher
```

---

## 🔬 **Feature Importance Analysis**

Add this to `train_payment_models.py` to see which features matter most:

```python
# After training XGBoost model
import matplotlib.pyplot as plt

feature_importance = pd.DataFrame({
    'feature': X_train.columns,
    'importance': xgb_model.feature_importances_
}).sort_values('importance', ascending=False)

print("\nTop 10 Most Important Features:")
print(feature_importance.head(10))

# Plot
plt.figure(figsize=(10, 6))
feature_importance.head(15).plot(x='feature', y='importance', kind='barh')
plt.title('Feature Importance')
plt.savefig('results/feature_importance.png')
```

---

## 📋 **Complete Workflow to Retrain Models**

### **Step 1: Extract Latest Data from SQL**
```bash
cd ClaimsFeatureExtractor
dotnet run
```

### **Step 2: Train New Models**
```bash
cd ../MLModelTraining
python train_payment_models.py
```

### **Step 3: Check Results**
```bash
cat results/model_results.csv
```

### **Step 4: Restart Prediction Service**
```bash
pkill -f ml_prediction_service
python ml_prediction_service.py
```

### **Step 5: Restart Dashboard**
```bash
cd ../ClaimsMLDashboard
dotnet run
```

---

## 🎯 **Quick Data Exploration Queries**

### **See Prediction Accuracy by Carrier:**
```sql
SELECT 
    CarrierName,
    COUNT(*) as ClaimCount,
    AVG(FinalInsPayment) as AvgInsPayment,
    STDEV(FinalInsPayment) as StdDevInsPayment,
    AVG(FinalPatPayment) as AvgPatPayment
FROM HistoricalClaims
WHERE ServiceDate >= DATEADD(YEAR, -2, GETDATE())
GROUP BY CarrierName
ORDER BY ClaimCount DESC;
```

### **See Procedure Code Distribution:**
```sql
SELECT 
    ProcedureCode,
    COUNT(*) as Count,
    AVG(FinalInsPayment) as AvgIns,
    MIN(FinalInsPayment) as MinIns,
    MAX(FinalInsPayment) as MaxIns
FROM HistoricalClaims
WHERE ProcedureCode IN ('V2020', 'V2100', 'V2781', 'V2784', 'V2750')
GROUP BY ProcedureCode
ORDER BY Count DESC;
```

---

## 💡 **Key Recommendations for Higher Accuracy**

1. **More Data**: Aim for 100K+ claims across 2-3 years
2. **Carrier-Specific Models**: VSP vs EyeMed have different payment patterns
3. **Seasonal Adjustments**: Q4 and Q1 often differ
4. **Plan Type**: Separate "Choice" vs "Signature" plans
5. **Geographic**: Add office ZIP code or region
6. **Provider Type**: Add doctor specialty or network status

---

## 🎉 **You're Ready!**

Your ML pipeline:
1. **SQL Database** → Historical claims data
2. **Feature Extractor** → Transforms to CSV with engineered features
3. **Python Training** → Builds XGBoost/RF models
4. **Prediction Service** → Flask API serves predictions
5. **Browser Extension** → Shows predictions in real-time!

**Start exploring your data and training better models!** 🚀
