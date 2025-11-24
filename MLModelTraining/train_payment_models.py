#!/usr/bin/env python3
"""
Claims Payment Prediction - ML Model Training
Train Random Forest and XGBoost models to predict insurance and patient payments
"""

import pandas as pd
import numpy as np
from sklearn.model_selection import train_test_split
from sklearn.preprocessing import LabelEncoder, StandardScaler
from sklearn.ensemble import RandomForestRegressor
from sklearn.metrics import mean_absolute_error, mean_squared_error, r2_score
import xgboost as xgb
import pickle
import json
from datetime import datetime

print("="*70)
print("  CLAIMS PAYMENT PREDICTION - ML MODEL TRAINING")
print("="*70)

# =============================================================================
# 1. LOAD DATA
# =============================================================================
print("\n[1/7] Loading data...")
data_path = '../ClaimsFeatureExtractor/output/'

df = pd.read_csv(f'{data_path}line_item_features.csv')
stats = pd.read_csv(f'{data_path}carrier_plan_stats.csv')

print(f"  ✓ Loaded {len(df):,} line items")
print(f"  ✓ Loaded {len(stats):,} carrier/plan statistics")

# =============================================================================
# 2. DATA CLEANING
# =============================================================================
print("\n[2/7] Cleaning data...")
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
print(f"  ✓ Clean dataset: {len(df_clean):,} records")

# =============================================================================
# 3. MERGE WITH HISTORICAL STATISTICS (BY YEAR)
# =============================================================================
print("\n[3/7] Merging with historical statistics (grouped by year)...")
df_clean = df_clean.merge(
    stats[[
        'CarrierName', 'PlanName', 'ProcedureCode', 'ServiceYear',
        'AvgFinalInsPayment', 'AvgFinalPatPayment', 'AvgPaymentRate',
        'StdDevInsPayment', 'AdjustmentRate', 'OutstandingRate'
    ]],
    on=['CarrierName', 'PlanName', 'ProcedureCode', 'ServiceYear'],
    how='left'
)

# Fill missing historical stats for columns that exist
hist_cols = ['AvgFinalInsPayment', 'AvgFinalPatPayment', 'AvgPaymentRate', 
             'StdDevInsPayment', 'AdjustmentRate', 'OutstandingRate']
for col in hist_cols:
    if col in df_clean.columns:
        df_clean[col] = df_clean[col].fillna(0)
print(f"  ✓ Merged {len(df_clean):,} records")

# =============================================================================
# 4. FEATURE ENGINEERING
# =============================================================================
print("\n[4/7] Engineering features...")

# Timing features
df_clean['IsWeekend'] = df_clean['ServiceDayOfWeek'].isin([1, 7]).astype(int)
df_clean['IsQ4'] = df_clean['ServiceMonth'].isin([10, 11, 12]).astype(int)

# ServiceYear as numeric feature (normalized)
df_clean['YearsSince2020'] = df_clean['ServiceYear'] - 2020

# Age groups
df_clean['AgeGroup'] = pd.cut(
    df_clean['PatientAge'], 
    bins=[0, 18, 35, 50, 65, 100], 
    labels=['0-18', '19-35', '36-50', '51-65', '66+']
)

print(f"  ✓ Created engineered features")

# =============================================================================
# 5. PREPARE FEATURES
# =============================================================================
print("\n[5/7] Preparing features...")

categorical_features = ['CarrierName', 'ProcedureCode', 'PatientSex', 'AgeGroup']

# Build numerical features list based on what's actually available
numerical_features = [
    'PatientAge', 'ServiceDayOfWeek', 'ServiceMonth', 'YearsSince2020',
    'HasAdjustment', 'IsWeekend', 'IsQ4'
]

# Encode categorical variables first
label_encoders = {}
df_encoded = df_clean.copy()

# Add historical features if they exist
hist_features = ['AvgFinalInsPayment', 'AvgFinalPatPayment', 'AvgPaymentRate',
                 'StdDevInsPayment', 'AdjustmentRate', 'OutstandingRate']
for feat in hist_features:
    if feat in df_encoded.columns:
        numerical_features.append(feat)

for col in categorical_features:
    le = LabelEncoder()
    df_encoded[col] = le.fit_transform(df_encoded[col].astype(str))
    label_encoders[col] = le

# Prepare feature matrix and targets
all_features = categorical_features + numerical_features
X = df_encoded[all_features]
y_ins = df_encoded['FinalInsPayment']
y_pat = df_encoded['FinalPatPayment']

# Train/Test Split
X_train, X_test, y_ins_train, y_ins_test, y_pat_train, y_pat_test = train_test_split(
    X, y_ins, y_pat, test_size=0.2, random_state=42
)

# Scale numerical features
scaler = StandardScaler()
X_train_scaled = X_train.copy()
X_test_scaled = X_test.copy()
X_train_scaled[numerical_features] = scaler.fit_transform(X_train[numerical_features])
X_test_scaled[numerical_features] = scaler.transform(X_test[numerical_features])

print(f"  ✓ Training set: {len(X_train):,} samples")
print(f"  ✓ Test set: {len(X_test):,} samples")
print(f"  ✓ Features: {len(all_features)}")

# =============================================================================
# 6. TRAIN MODELS
# =============================================================================
print("\n[6/7] Training models...")
results = {}

# === INSURANCE PAYMENT MODELS ===
print("\n  [A] Training Insurance Payment Models...")

# Random Forest
print("    - Random Forest...")
rf_ins = RandomForestRegressor(
    n_estimators=100, max_depth=15, min_samples_split=20,
    random_state=42, n_jobs=-1
)
rf_ins.fit(X_train_scaled, y_ins_train)
y_ins_pred_rf = rf_ins.predict(X_test_scaled)

mae = mean_absolute_error(y_ins_test, y_ins_pred_rf)
rmse = np.sqrt(mean_squared_error(y_ins_test, y_ins_pred_rf))
r2 = r2_score(y_ins_test, y_ins_pred_rf)
results['RF_Insurance'] = {'MAE': mae, 'RMSE': rmse, 'R2': r2}
print(f"      MAE: ${mae:,.2f}  |  RMSE: ${rmse:,.2f}  |  R²: {r2:.4f}")

# XGBoost
print("    - XGBoost...")
xgb_ins = xgb.XGBRegressor(
    n_estimators=100, max_depth=8, learning_rate=0.1,
    random_state=42, n_jobs=-1, verbosity=0
)
xgb_ins.fit(X_train_scaled, y_ins_train)
y_ins_pred_xgb = xgb_ins.predict(X_test_scaled)

mae = mean_absolute_error(y_ins_test, y_ins_pred_xgb)
rmse = np.sqrt(mean_squared_error(y_ins_test, y_ins_pred_xgb))
r2 = r2_score(y_ins_test, y_ins_pred_xgb)
results['XGB_Insurance'] = {'MAE': mae, 'RMSE': rmse, 'R2': r2}
print(f"      MAE: ${mae:,.2f}  |  RMSE: ${rmse:,.2f}  |  R²: {r2:.4f}")

# === PATIENT PAYMENT MODELS ===
print("\n  [B] Training Patient Payment Models...")

# Random Forest
print("    - Random Forest...")
rf_pat = RandomForestRegressor(
    n_estimators=100, max_depth=15, min_samples_split=20,
    random_state=42, n_jobs=-1
)
rf_pat.fit(X_train_scaled, y_pat_train)
y_pat_pred_rf = rf_pat.predict(X_test_scaled)

mae = mean_absolute_error(y_pat_test, y_pat_pred_rf)
rmse = np.sqrt(mean_squared_error(y_pat_test, y_pat_pred_rf))
r2 = r2_score(y_pat_test, y_pat_pred_rf)
results['RF_Patient'] = {'MAE': mae, 'RMSE': rmse, 'R2': r2}
print(f"      MAE: ${mae:,.2f}  |  RMSE: ${rmse:,.2f}  |  R²: {r2:.4f}")

# XGBoost
print("    - XGBoost...")
xgb_pat = xgb.XGBRegressor(
    n_estimators=100, max_depth=8, learning_rate=0.1,
    random_state=42, n_jobs=-1, verbosity=0
)
xgb_pat.fit(X_train_scaled, y_pat_train)
y_pat_pred_xgb = xgb_pat.predict(X_test_scaled)

mae = mean_absolute_error(y_pat_test, y_pat_pred_xgb)
rmse = np.sqrt(mean_squared_error(y_pat_test, y_pat_pred_xgb))
r2 = r2_score(y_pat_test, y_pat_pred_xgb)
results['XGB_Patient'] = {'MAE': mae, 'RMSE': rmse, 'R2': r2}
print(f"      MAE: ${mae:,.2f}  |  RMSE: ${rmse:,.2f}  |  R²: {r2:.4f}")

# =============================================================================
# 7. SAVE MODELS & RESULTS
# =============================================================================
print("\n[7/7] Saving models and results...")

# Save models
with open('models/rf_insurance.pkl', 'wb') as f:
    pickle.dump(rf_ins, f)
with open('models/xgb_insurance.pkl', 'wb') as f:
    pickle.dump(xgb_ins, f)
with open('models/rf_patient.pkl', 'wb') as f:
    pickle.dump(rf_pat, f)
with open('models/xgb_patient.pkl', 'wb') as f:
    pickle.dump(xgb_pat, f)

# Save encoders and scaler
with open('models/label_encoders.pkl', 'wb') as f:
    pickle.dump(label_encoders, f)
with open('models/scaler.pkl', 'wb') as f:
    pickle.dump(scaler, f)

# Save feature names
with open('models/feature_config.json', 'w') as f:
    json.dump({
        'categorical_features': categorical_features,
        'numerical_features': numerical_features,
        'all_features': all_features
    }, f, indent=2)

# Save results
results_df = pd.DataFrame(results).T
results_df.to_csv('results/model_results.csv')

with open('results/training_summary.txt', 'w') as f:
    f.write(f"Training Summary - {datetime.now().strftime('%Y-%m-%d %H:%M:%S')}\n")
    f.write("="*70 + "\n\n")
    f.write(f"Training Data: {len(X_train):,} samples\n")
    f.write(f"Test Data: {len(X_test):,} samples\n")
    f.write(f"Features: {len(all_features)}\n\n")
    f.write("Model Results:\n")
    f.write(results_df.to_string())

print(f"  ✓ Saved 4 models to models/")
print(f"  ✓ Saved results to results/")

# =============================================================================
# SUMMARY
# =============================================================================
print("\n" + "="*70)
print("  TRAINING COMPLETE!")
print("="*70)
print("\nModel Performance Summary:")
print(results_df.to_string())
print("\nFiles created:")
print("  - models/rf_insurance.pkl, xgb_insurance.pkl")
print("  - models/rf_patient.pkl, xgb_patient.pkl")
print("  - models/label_encoders.pkl, scaler.pkl")
print("  - results/model_results.csv")
print("="*70)
