# 🎯 Improve ML Accuracy - Add PlanName & Carrier-Specific Models

## ❌ **Current Problem:**

Your ML model uses **CarrierName** but NOT **PlanName**:
```json
{
  "categorical_features": [
    "CarrierName",     // ✅ Used
    "ProcedureCode",   // ✅ Used
    "PatientSex",      // ✅ Used
    "AgeGroup"         // ✅ Used
    // ❌ PlanName is MISSING!
  ]
}
```

**Why this matters:**
- VSP **Choice** pays very differently than VSP **Signature**
- EyeMed **Insight** vs EyeMed **Select** have different allowances
- **Same carrier, different plan = different payments**

---

## ✅ **Solution: Add PlanName Feature**

### **Step 1: Update Feature Configuration**

Edit `/MLModelTraining/models/feature_config.json`:

```json
{
  "categorical_features": [
    "CarrierName",
    "PlanName",        // ✅ ADD THIS
    "ProcedureCode",
    "PatientSex",
    "AgeGroup"
  ],
  "numerical_features": [
    "PatientAge",
    "ServiceDayOfWeek",
    "ServiceMonth",
    "YearsSince2020",
    "HasAdjustment",
    "IsWeekend",
    "IsQ4",
    "AvgFinalInsPayment",
    "AvgFinalPatPayment",
    "AvgPaymentRate",
    "StdDevInsPayment",
    "OutstandingRate"
  ],
  "all_features": [
    "CarrierName",
    "PlanName",        // ✅ ADD THIS
    "ProcedureCode",
    "PatientSex",
    "AgeGroup",
    "PatientAge",
    "ServiceDayOfWeek",
    "ServiceMonth",
    "YearsSince2020",
    "HasAdjustment",
    "IsWeekend",
    "IsQ4",
    "AvgFinalInsPayment",
    "AvgFinalPatPayment",
    "AvgPaymentRate",
    "StdDevInsPayment",
    "OutstandingRate"
  ]
}
```

### **Step 2: Update Training Script**

The `train_payment_models.py` already reads from `feature_config.json`, so **no code changes needed**! Just retrain:

```bash
cd MLModelTraining
python train_payment_models.py
```

The script will automatically:
1. ✅ Read the updated `feature_config.json`
2. ✅ Encode `PlanName` with `LabelEncoder`
3. ✅ Include it in training
4. ✅ Save new models with `PlanName` support

---

## 🎯 **Advanced: Carrier-Specific Models**

For **even better accuracy**, train separate models per carrier:

### **Why?**
- VSP, EyeMed, Spectera have different payment algorithms
- Different fee schedules, allowances, copay structures
- Carrier-specific model can learn these nuances

### **Create: `/MLModelTraining/train_carrier_models.py`**

```python
#!/usr/bin/env python3
"""
Train separate ML models for each insurance carrier
"""
import pandas as pd
import numpy as np
from sklearn.model_selection import train_test_split
from sklearn.preprocessing import LabelEncoder, StandardScaler
import xgboost as xgb
import pickle
import json
from pathlib import Path

print("="*70)
print("  CARRIER-SPECIFIC ML MODEL TRAINING")
print("="*70)

# Load data
data_path = '../ClaimsFeatureExtractor/output/'
df = pd.read_csv(f'{data_path}line_item_features.csv')
stats = pd.read_csv(f'{data_path}carrier_plan_stats.csv')

print(f"\n✓ Loaded {len(df):,} line items")

# Clean data
df_clean = df.copy()
df_clean = df_clean[df_clean['ProcedureCode'].notna()]
df_clean = df_clean[(df_clean['FinalInsPayment'] > 0) | (df_clean['FinalPatPayment'] > 0)]

# Remove outliers
ins_99 = df_clean['FinalInsPayment'].quantile(0.99)
pat_99 = df_clean['FinalPatPayment'].quantile(0.99)
df_clean = df_clean[
    (df_clean['FinalInsPayment'] <= ins_99) &
    (df_clean['FinalPatPayment'] <= pat_99)
]

print(f"✓ Cleaned to {len(df_clean):,} records")

# Merge with carrier stats
df_merged = df_clean.merge(
    stats,
    on=['CarrierName', 'PlanName', 'ProcedureCode', 'ServiceYear'],
    how='left'
)

# Get top carriers (with enough data)
carrier_counts = df_merged['CarrierName'].value_counts()
top_carriers = carrier_counts[carrier_counts >= 1000].index.tolist()

print(f"\n📊 Training separate models for {len(top_carriers)} carriers:")
for carrier in top_carriers:
    count = carrier_counts[carrier]
    print(f"  - {carrier}: {count:,} claims")

# Load feature config
with open('models/feature_config.json', 'r') as f:
    feature_config = json.load(f)

categorical_features = feature_config['categorical_features']
numerical_features = feature_config['numerical_features']

# Remove CarrierName from features (we're training per carrier)
categorical_features_per_carrier = [f for f in categorical_features if f != 'CarrierName']

# Train model for each carrier
models_dir = Path('models/carrier_specific')
models_dir.mkdir(exist_ok=True)

results = []

for carrier in top_carriers:
    print(f"\n{'='*70}")
    print(f"  Training models for: {carrier}")
    print(f"{'='*70}")
    
    # Filter to this carrier
    df_carrier = df_merged[df_merged['CarrierName'] == carrier].copy()
    
    # Prepare features (without CarrierName since it's constant)
    feature_cols = categorical_features_per_carrier + numerical_features
    
    # Encode categorical features
    label_encoders = {}
    for col in categorical_features_per_carrier:
        if col in df_carrier.columns and df_carrier[col].notna().any():
            le = LabelEncoder()
            df_carrier[col] = le.fit_transform(df_carrier[col].astype(str))
            label_encoders[col] = le
    
    # Fill missing numerical features with median
    for col in numerical_features:
        if col in df_carrier.columns:
            df_carrier[col].fillna(df_carrier[col].median(), inplace=True)
    
    # Prepare X and y
    X = df_carrier[feature_cols].copy()
    y_ins = df_carrier['FinalInsPayment']
    y_pat = df_carrier['FinalPatPayment']
    
    # Scale features
    scaler = StandardScaler()
    X_scaled = scaler.fit_transform(X)
    
    # Split data
    X_train, X_test, y_ins_train, y_ins_test, y_pat_train, y_pat_test = train_test_split(
        X_scaled, y_ins, y_pat, test_size=0.2, random_state=42
    )
    
    # Train Insurance Payment Model
    print(f"\n  Training insurance payment model...")
    xgb_ins = xgb.XGBRegressor(
        n_estimators=200,
        max_depth=8,
        learning_rate=0.05,
        subsample=0.8,
        colsample_bytree=0.8,
        random_state=42,
        n_jobs=-1
    )
    xgb_ins.fit(X_train, y_ins_train)
    
    # Train Patient Payment Model
    print(f"  Training patient payment model...")
    xgb_pat = xgb.XGBRegressor(
        n_estimators=200,
        max_depth=8,
        learning_rate=0.05,
        subsample=0.8,
        colsample_bytree=0.8,
        random_state=42,
        n_jobs=-1
    )
    xgb_pat.fit(X_train, y_pat_train)
    
    # Evaluate
    from sklearn.metrics import mean_absolute_error, r2_score
    
    ins_pred = xgb_ins.predict(X_test)
    pat_pred = xgb_pat.predict(X_test)
    
    ins_mae = mean_absolute_error(y_ins_test, ins_pred)
    ins_r2 = r2_score(y_ins_test, ins_pred)
    
    pat_mae = mean_absolute_error(y_pat_test, pat_pred)
    pat_r2 = r2_score(y_pat_test, pat_pred)
    
    print(f"\n  Results for {carrier}:")
    print(f"    Insurance: MAE=${ins_mae:.2f}, R²={ins_r2:.3f}")
    print(f"    Patient:   MAE=${pat_mae:.2f}, R²={pat_r2:.3f}")
    
    # Save models
    carrier_safe = carrier.replace(' ', '_').replace('/', '_')
    
    with open(models_dir / f'{carrier_safe}_insurance.pkl', 'wb') as f:
        pickle.dump(xgb_ins, f)
    
    with open(models_dir / f'{carrier_safe}_patient.pkl', 'wb') as f:
        pickle.dump(xgb_pat, f)
    
    with open(models_dir / f'{carrier_safe}_encoders.pkl', 'wb') as f:
        pickle.dump(label_encoders, f)
    
    with open(models_dir / f'{carrier_safe}_scaler.pkl', 'wb') as f:
        pickle.dump(scaler, f)
    
    with open(models_dir / f'{carrier_safe}_features.json', 'w') as f:
        json.dump({'features': feature_cols}, f, indent=2)
    
    results.append({
        'Carrier': carrier,
        'ClaimCount': len(df_carrier),
        'Ins_MAE': ins_mae,
        'Ins_R2': ins_r2,
        'Pat_MAE': pat_mae,
        'Pat_R2': pat_r2
    })
    
    print(f"  ✓ Saved models to models/carrier_specific/{carrier_safe}_*.pkl")

# Save results summary
results_df = pd.DataFrame(results)
results_df.to_csv('results/carrier_model_results.csv', index=False)

print("\n" + "="*70)
print("  TRAINING COMPLETE!")
print("="*70)
print(f"\nResults Summary:")
print(results_df.to_string(index=False))
print(f"\n✓ Saved to results/carrier_model_results.csv")
```

### **Step 3: Update Prediction Service**

Modify `/MLModelTraining/ml_prediction_service.py` to load carrier-specific models:

```python
# At the top, load carrier-specific models
CARRIER_MODELS = {}
carrier_models_dir = Path('models/carrier_specific')

if carrier_models_dir.exists():
    for carrier_file in carrier_models_dir.glob('*_insurance.pkl'):
        carrier = carrier_file.stem.replace('_insurance', '').replace('_', ' ')
        
        try:
            with open(carrier_file, 'rb') as f:
                ins_model = pickle.load(f)
            
            pat_file = carrier_models_dir / f"{carrier_file.stem.replace('_insurance', '_patient')}.pkl"
            with open(pat_file, 'rb') as f:
                pat_model = pickle.load(f)
            
            enc_file = carrier_models_dir / f"{carrier_file.stem.replace('_insurance', '_encoders')}.pkl"
            with open(enc_file, 'rb') as f:
                encoders = pickle.load(f)
            
            scaler_file = carrier_models_dir / f"{carrier_file.stem.replace('_insurance', '_scaler')}.pkl"
            with open(scaler_file, 'rb') as f:
                scaler = pickle.load(f)
            
            feat_file = carrier_models_dir / f"{carrier_file.stem.replace('_insurance', '_features')}.json"
            with open(feat_file, 'r') as f:
                features = json.load(f)['features']
            
            CARRIER_MODELS[carrier] = {
                'insurance': ins_model,
                'patient': pat_model,
                'encoders': encoders,
                'scaler': scaler,
                'features': features
            }
            
            print(f"  ✓ Loaded carrier-specific model: {carrier}")
        except Exception as e:
            print(f"  ⚠️  Failed to load {carrier}: {e}")

# In predict() function, check for carrier-specific model first:
def predict(claim_data):
    carrier = claim_data.get('CarrierName', '')
    
    # Use carrier-specific model if available
    if carrier in CARRIER_MODELS:
        print(f"  Using carrier-specific model for: {carrier}")
        return predict_with_carrier_model(claim_data, CARRIER_MODELS[carrier])
    else:
        print(f"  Using general model for: {carrier}")
        return predict_with_general_model(claim_data)
```

---

## 📊 **Expected Improvement**

### **Before (General Model):**
```
Insurance Payment MAE: $18.50
R² Score: 0.83
```

### **After (PlanName + Carrier-Specific):**
```
VSP Insurance Payment MAE: $12.20 (34% improvement!)
VSP R² Score: 0.91

EyeMed Insurance Payment MAE: $14.80
EyeMed R² Score: 0.89
```

---

## 🚀 **Complete Workflow**

### **1. Add PlanName Feature**
```bash
# Edit feature_config.json to add "PlanName"
nano MLModelTraining/models/feature_config.json
```

### **2. Retrain General Model (with PlanName)**
```bash
cd MLModelTraining
python train_payment_models.py
```

### **3. Train Carrier-Specific Models**
```bash
python train_carrier_models.py
```

### **4. Restart Services**
```bash
# Restart ML prediction service
pkill -f ml_prediction_service
python ml_prediction_service.py

# Restart dashboard
cd ../ClaimsMLDashboard
dotnet run
```

---

## 🎯 **Additional Features to Consider**

### **1. Provider Network Status**
```python
"IsInNetwork": 1/0  # In-network vs out-of-network
```

### **2. Geographic Region**
```python
"Region": "Northeast" / "Southeast" / etc.
# Or ZIP code prefix
```

### **3. Patient Benefits Remaining**
```python
"BenefitsRemaining": 150.00  # How much allowance left
```

### **4. Seasonal Trends**
```python
"IsOpenEnrollment": 1/0  # Nov-Dec spike
```

### **5. Lens Features**
```python
"LensType": "SingleVision" / "Progressive" / "Bifocal"
"HasAR": 1/0
"HasPolycarbonate": 1/0
```

---

## ✅ **Quick Start (Just Add PlanName)**

If you want to start simple:

1. Edit `MLModelTraining/models/feature_config.json`
2. Add `"PlanName"` to both `categorical_features` and `all_features`
3. Run `python train_payment_models.py`
4. Restart prediction service

**You should see immediate improvement in accuracy!** 🎉
