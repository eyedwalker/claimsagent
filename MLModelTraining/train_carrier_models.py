#!/usr/bin/env python3
"""
Carrier-Specific ML Model Training
Train separate XGBoost models for each insurance carrier for better accuracy
"""

import pandas as pd
import numpy as np
from sklearn.model_selection import train_test_split
from sklearn.preprocessing import LabelEncoder, StandardScaler
from sklearn.metrics import mean_absolute_error, mean_squared_error, r2_score
import xgboost as xgb
import pickle
import json
from pathlib import Path

print("="*70)
print("  CARRIER-SPECIFIC ML MODEL TRAINING")
print("="*70)

# =============================================================================
# 1. LOAD DATA
# =============================================================================
print("\n[1/5] Loading data...")
data_path = '../ClaimsFeatureExtractor/output/'

df = pd.read_csv(f'{data_path}line_item_features.csv')
stats = pd.read_csv(f'{data_path}carrier_plan_stats.csv')

print(f"  ✓ Loaded {len(df):,} line items")
print(f"  ✓ Loaded {len(stats):,} carrier/plan statistics")

# =============================================================================
# 2. CLEAN AND MERGE DATA
# =============================================================================
print("\n[2/5] Cleaning and merging data...")
df_clean = df.copy()

# Remove missing procedure codes
df_clean = df_clean[df_clean['ProcedureCode'].notna()]

# Filter to records with actual payments
df_clean = df_clean[(df_clean['FinalInsPayment'] > 0) | (df_clean['FinalPatPayment'] > 0)]
print(f"  ✓ Filtered to {len(df_clean):,} records with payments")

# Remove extreme outliers (>99th percentile)
ins_99 = df_clean['FinalInsPayment'].quantile(0.99)
pat_99 = df_clean['FinalPatPayment'].quantile(0.99)
df_clean = df_clean[
    (df_clean['FinalInsPayment'] <= ins_99) & 
    (df_clean['FinalPatPayment'] <= pat_99)
]

# Fill missing values
df_clean['PatientAge'].fillna(df_clean['PatientAge'].median(), inplace=True)
df_clean['PatientSex'].fillna('U', inplace=True)

# Merge with historical statistics
df_merged = df_clean.merge(
    stats,
    on=['CarrierName', 'PlanName', 'ProcedureCode', 'ServiceYear'],
    how='left'
)

# Fill missing historical stats
hist_cols = ['AvgFinalInsPayment', 'AvgFinalPatPayment', 'AvgPaymentRate', 
             'StdDevInsPayment', 'OutstandingRate']
for col in hist_cols:
    if col in df_merged.columns:
        df_merged[col] = df_merged[col].fillna(0)

# Feature engineering
df_merged['IsWeekend'] = df_merged['ServiceDayOfWeek'].isin([1, 7]).astype(int)
df_merged['IsQ4'] = df_merged['ServiceMonth'].isin([10, 11, 12]).astype(int)
df_merged['YearsSince2020'] = df_merged['ServiceYear'] - 2020
df_merged['AgeGroup'] = pd.cut(
    df_merged['PatientAge'], 
    bins=[0, 18, 35, 50, 65, 100], 
    labels=['0-18', '19-35', '36-50', '51-65', '66+']
).astype(str)
if 'AdjustmentRate' in df_merged.columns:
    df_merged['HasAdjustment'] = (df_merged['AdjustmentRate'] > 0).astype(int)
else:
    df_merged['HasAdjustment'] = 0

print(f"  ✓ Clean dataset: {len(df_merged):,} records")

# =============================================================================
# 3. IDENTIFY TOP CARRIERS
# =============================================================================
print("\n[3/5] Identifying carriers with sufficient data...")
carrier_counts = df_merged['CarrierName'].value_counts()
min_records = 1000  # Minimum records needed to train a carrier-specific model

top_carriers = carrier_counts[carrier_counts >= min_records].index.tolist()

print(f"\n📊 Will train models for {len(top_carriers)} carriers:")
for carrier in top_carriers:
    count = carrier_counts[carrier]
    print(f"  - {carrier}: {count:,} claims")

if len(top_carriers) == 0:
    print("\n❌ ERROR: No carriers have enough data to train models!")
    print(f"   Minimum required: {min_records:,} records")
    print(f"   Largest carrier: {carrier_counts.max():,} records")
    exit(1)

# =============================================================================
# 4. LOAD FEATURE CONFIGURATION
# =============================================================================
print("\n[4/5] Loading feature configuration...")
with open('models/feature_config.json', 'r') as f:
    feature_config = json.load(f)

categorical_features = feature_config['categorical_features']
numerical_features = feature_config['numerical_features']

# Remove CarrierName from features since we're training per carrier
categorical_features_per_carrier = [f for f in categorical_features if f != 'CarrierName']

print(f"  ✓ Categorical features (per carrier): {categorical_features_per_carrier}")
print(f"  ✓ Numerical features: {numerical_features}")

# =============================================================================
# 5. TRAIN CARRIER-SPECIFIC MODELS
# =============================================================================
print("\n[5/5] Training carrier-specific models...")

# Create output directory
models_dir = Path('models/carrier_specific')
models_dir.mkdir(exist_ok=True)

results_dir = Path('results')
results_dir.mkdir(exist_ok=True)

results = []

for carrier in top_carriers:
    print(f"\n{'='*70}")
    print(f"  Training models for: {carrier}")
    print(f"{'='*70}")
    
    # Filter to this carrier
    df_carrier = df_merged[df_merged['CarrierName'] == carrier].copy()
    
    print(f"  Records: {len(df_carrier):,}")
    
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
    
    print(f"  Training set: {len(X_train):,} | Test set: {len(X_test):,}")
    
    # Train Insurance Payment Model
    print(f"  Training insurance payment model...")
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
    ins_pred = xgb_ins.predict(X_test)
    pat_pred = xgb_pat.predict(X_test)
    
    ins_mae = mean_absolute_error(y_ins_test, ins_pred)
    ins_rmse = np.sqrt(mean_squared_error(y_ins_test, ins_pred))
    ins_r2 = r2_score(y_ins_test, ins_pred)
    
    pat_mae = mean_absolute_error(y_pat_test, pat_pred)
    pat_rmse = np.sqrt(mean_squared_error(y_pat_test, pat_pred))
    pat_r2 = r2_score(y_pat_test, pat_pred)
    
    print(f"\n  📊 Results for {carrier}:")
    print(f"    Insurance: MAE=${ins_mae:.2f}, RMSE=${ins_rmse:.2f}, R²={ins_r2:.3f}")
    print(f"    Patient:   MAE=${pat_mae:.2f}, RMSE=${pat_rmse:.2f}, R²={pat_r2:.3f}")
    
    # Save models
    carrier_safe = carrier.replace(' ', '_').replace('/', '_').replace('(', '').replace(')', '')
    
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
        'TrainCount': len(X_train),
        'TestCount': len(X_test),
        'Ins_MAE': ins_mae,
        'Ins_RMSE': ins_rmse,
        'Ins_R2': ins_r2,
        'Pat_MAE': pat_mae,
        'Pat_RMSE': pat_rmse,
        'Pat_R2': pat_r2
    })
    
    print(f"  ✓ Saved models to models/carrier_specific/{carrier_safe}_*.pkl")

# Save results summary
results_df = pd.DataFrame(results)
results_df.to_csv('results/carrier_model_results.csv', index=False)

print("\n" + "="*70)
print("  TRAINING COMPLETE!")
print("="*70)
print(f"\n📊 Results Summary:\n")
print(results_df.to_string(index=False))
print(f"\n✓ Saved {len(top_carriers)} carrier-specific models")
print(f"✓ Results saved to results/carrier_model_results.csv")
print(f"\n💡 Next steps:")
print(f"  1. Update ml_prediction_service.py to load carrier-specific models")
print(f"  2. Restart the ML prediction service")
print(f"  3. Test predictions with your browser extension")
