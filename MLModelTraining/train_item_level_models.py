#!/usr/bin/env python3
"""
Item-Level Payment Prediction - ML Model Training
==================================================

Trains models to predict insurance benefits and patient responsibility
for EACH ITEM TYPE (Frame, Lens, Coatings, etc.)

Output: Separate models per item type OR one model with ItemType as feature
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
import os
from datetime import datetime
from pathlib import Path

print("="*70)
print("  ITEM-LEVEL PAYMENT PREDICTION - ML MODEL TRAINING")
print("="*70)

# =============================================================================
# CONFIGURATION
# =============================================================================
DATA_DIR = '../MLFeatureExtractor/ml_data_item_level'
MODELS_DIR = 'models/item_level'
RESULTS_DIR = 'results/item_level'

# Create directories
os.makedirs(MODELS_DIR, exist_ok=True)
os.makedirs(RESULTS_DIR, exist_ok=True)

# Training configuration
TRAIN_SEPARATE_MODELS = True  # Train separate model per item type
ITEM_TYPES_TO_TRAIN = ['Frame', 'LensBase', 'MaterialAddon', 'ColorCoatAddon', 'Coating']

# =============================================================================
# 1. LOAD DATA
# =============================================================================
print("\n[1/8] Loading item-level data...")

# Find the most recent features file
feature_files = list(Path(DATA_DIR).glob('item_level_features_*.csv'))
if not feature_files:
    print(f"❌ No feature files found in {DATA_DIR}")
    print(f"   Please run extract_item_level_features.py first!")
    exit(1)

latest_file = max(feature_files, key=lambda p: p.stat().st_mtime)
print(f"  Loading: {latest_file.name}")

df = pd.read_csv(latest_file)
print(f"  ✓ Loaded {len(df):,} item records")
print(f"  ✓ Item types: {df['ItemTypeName'].unique()}")

# Load statistics if available
stats_files = list(Path(DATA_DIR).glob('item_type_stats_*.csv'))
if stats_files:
    latest_stats = max(stats_files, key=lambda p: p.stat().st_mtime)
    stats = pd.read_csv(latest_stats)
    print(f"  ✓ Loaded {len(stats):,} carrier/plan/item statistics")
else:
    stats = None
    print("  ⚠️  No statistics file found")

# =============================================================================
# 2. DATA CLEANING
# =============================================================================
print("\n[2/8] Cleaning data...")
df_clean = df.copy()

# Filter to relevant item types
if TRAIN_SEPARATE_MODELS:
    df_clean = df_clean[df_clean['ItemTypeName'].isin(ITEM_TYPES_TO_TRAIN)]
    print(f"  ✓ Filtered to {ITEM_TYPES_TO_TRAIN}")

# Remove records with no insurance benefit or patient responsibility
df_clean = df_clean[
    (df_clean['InsuranceBenefit'] > 0) | 
    (df_clean['PatientResponsibility'] > 0)
]

# Remove extreme outliers (>99th percentile)
for col in ['InsuranceBenefit', 'PatientResponsibility', 'RetailPrice']:
    percentile_99 = df_clean[col].quantile(0.99)
    df_clean = df_clean[df_clean[col] <= percentile_99]

# Fill missing values
df_clean['PatientAge'].fillna(df_clean['PatientAge'].median(), inplace=True)
df_clean['PatientSex'].fillna('U', inplace=True)
df_clean['OfficeNum'].fillna('Unknown', inplace=True)

print(f"  ✓ Clean dataset: {len(df_clean):,} records")
print(f"  ✓ Distribution:")
for item_type in df_clean['ItemTypeName'].value_counts().items():
    print(f"     {item_type[0]}: {item_type[1]:,}")

# =============================================================================
# 3. PREPARE FEATURES
# =============================================================================
print("\n[3/8] Preparing features...")

# Categorical features
categorical_features = [
    'CarrierName', 
    'ItemTypeName',  # KEY: Differentiates Frame vs Lens vs Coating
    'PatientSex', 
    'AgeGroup'
]

# Numerical features
numerical_features = [
    'RetailPrice',  # KEY: Input price
    'AllowedAmount',
    'PatientAge',
    'ServiceMonth',
    'ServiceDayOfWeek',
    'HasModifiers',
    'NumModifiers',
    'NumLineItems',
    'NumItemsInOrder',
    'IsWeekend',
    'IsQ4',
    'IsLensRelated',
    'IsCoatingRelated'
]

# Add historical stats if available
if 'AvgBenefitCoverageRate' in df_clean.columns:
    historical_features = [
        'AvgBenefitCoverageRate',
        'AvgPatientRespRate',
        'AvgInsuranceBenefit',
        'AvgPatientResp',
        'AvgRetailPrice'
    ]
    for feat in historical_features:
        if feat in df_clean.columns:
            df_clean[feat] = df_clean[feat].fillna(0)
            numerical_features.append(feat)

print(f"  ✓ Categorical features: {len(categorical_features)}")
print(f"  ✓ Numerical features: {len(numerical_features)}")

# =============================================================================
# 4. ENCODE CATEGORICAL FEATURES
# =============================================================================
print("\n[4/8] Encoding categorical features...")

label_encoders = {}
df_encoded = df_clean.copy()

for col in categorical_features:
    le = LabelEncoder()
    df_encoded[col] = le.fit_transform(df_encoded[col].astype(str))
    label_encoders[col] = le

all_features = categorical_features + numerical_features
print(f"  ✓ Total features: {len(all_features)}")

# =============================================================================
# 5. SPLIT DATA
# =============================================================================
print("\n[5/8] Splitting train/test sets...")

X = df_encoded[all_features]
y_insurance = df_encoded['InsuranceBenefit']
y_patient = df_encoded['PatientResponsibility']

X_train, X_test, y_ins_train, y_ins_test, y_pat_train, y_pat_test = train_test_split(
    X, y_insurance, y_patient, test_size=0.2, random_state=42
)

# Scale numerical features
scaler = StandardScaler()
X_train_scaled = X_train.copy()
X_test_scaled = X_test.copy()
X_train_scaled[numerical_features] = scaler.fit_transform(X_train[numerical_features])
X_test_scaled[numerical_features] = scaler.transform(X_test[numerical_features])

print(f"  ✓ Training set: {len(X_train):,} samples")
print(f"  ✓ Test set: {len(X_test):,} samples")

# =============================================================================
# 6. TRAIN UNIFIED MODELS (All Item Types Together)
# =============================================================================
print("\n[6/8] Training unified models (all item types)...")

results = {}

# === INSURANCE BENEFIT MODEL ===
print("\n  [A] Training Insurance Benefit Model...")
print("    - XGBoost...")
xgb_ins_unified = xgb.XGBRegressor(
    n_estimators=200,
    max_depth=8,
    learning_rate=0.05,
    subsample=0.8,
    colsample_bytree=0.8,
    random_state=42,
    n_jobs=-1,
    verbosity=0
)
xgb_ins_unified.fit(X_train_scaled, y_ins_train)
y_ins_pred = xgb_ins_unified.predict(X_test_scaled)

mae = mean_absolute_error(y_ins_test, y_ins_pred)
rmse = np.sqrt(mean_squared_error(y_ins_test, y_ins_pred))
r2 = r2_score(y_ins_test, y_ins_pred)
results['Unified_Insurance'] = {'MAE': mae, 'RMSE': rmse, 'R2': r2}
print(f"      MAE: ${mae:.2f}  |  RMSE: ${rmse:.2f}  |  R²: {r2:.4f}")

# Save unified insurance model
with open(f'{MODELS_DIR}/xgb_insurance_unified.pkl', 'wb') as f:
    pickle.dump(xgb_ins_unified, f)

# === PATIENT RESPONSIBILITY MODEL ===
print("\n  [B] Training Patient Responsibility Model...")
print("    - XGBoost...")
xgb_pat_unified = xgb.XGBRegressor(
    n_estimators=200,
    max_depth=8,
    learning_rate=0.05,
    subsample=0.8,
    colsample_bytree=0.8,
    random_state=42,
    n_jobs=-1,
    verbosity=0
)
xgb_pat_unified.fit(X_train_scaled, y_pat_train)
y_pat_pred = xgb_pat_unified.predict(X_test_scaled)

mae = mean_absolute_error(y_pat_test, y_pat_pred)
rmse = np.sqrt(mean_squared_error(y_pat_test, y_pat_pred))
r2 = r2_score(y_pat_test, y_pat_pred)
results['Unified_Patient'] = {'MAE': mae, 'RMSE': rmse, 'R2': r2}
print(f"      MAE: ${mae:.2f}  |  RMSE: ${rmse:.2f}  |  R²: {r2:.4f}")

# Save unified patient model
with open(f'{MODELS_DIR}/xgb_patient_unified.pkl', 'wb') as f:
    pickle.dump(xgb_pat_unified, f)

# =============================================================================
# 7. TRAIN ITEM-TYPE SPECIFIC MODELS (Optional but Recommended)
# =============================================================================
if TRAIN_SEPARATE_MODELS:
    print("\n[7/8] Training item-type specific models...")
    
    item_type_models = {}
    
    for item_type in ITEM_TYPES_TO_TRAIN:
        print(f"\n  [{item_type}]")
        
        # Filter data for this item type
        item_mask_train = df_encoded.loc[X_train.index, 'ItemTypeName'] == label_encoders['ItemTypeName'].transform([item_type])[0]
        item_mask_test = df_encoded.loc[X_test.index, 'ItemTypeName'] == label_encoders['ItemTypeName'].transform([item_type])[0]
        
        if item_mask_train.sum() < 100:
            print(f"    ⚠️  Insufficient training data ({item_mask_train.sum()} samples), skipping...")
            continue
        
        X_train_item = X_train_scaled[item_mask_train]
        X_test_item = X_test_scaled[item_mask_test]
        y_ins_train_item = y_ins_train[item_mask_train]
        y_ins_test_item = y_ins_test[item_mask_test]
        y_pat_train_item = y_pat_train[item_mask_train]
        y_pat_test_item = y_pat_test[item_mask_test]
        
        print(f"    Training samples: {len(X_train_item):,}")
        print(f"    Test samples: {len(X_test_item):,}")
        
        # Insurance Benefit Model
        print(f"    - Insurance model...")
        xgb_ins = xgb.XGBRegressor(
            n_estimators=150,
            max_depth=6,
            learning_rate=0.05,
            random_state=42,
            n_jobs=-1,
            verbosity=0
        )
        xgb_ins.fit(X_train_item, y_ins_train_item)
        y_ins_pred_item = xgb_ins.predict(X_test_item)
        
        mae_ins = mean_absolute_error(y_ins_test_item, y_ins_pred_item)
        rmse_ins = np.sqrt(mean_squared_error(y_ins_test_item, y_ins_pred_item))
        r2_ins = r2_score(y_ins_test_item, y_ins_pred_item)
        print(f"      MAE: ${mae_ins:.2f}  |  R²: {r2_ins:.4f}")
        
        # Patient Responsibility Model
        print(f"    - Patient model...")
        xgb_pat = xgb.XGBRegressor(
            n_estimators=150,
            max_depth=6,
            learning_rate=0.05,
            random_state=42,
            n_jobs=-1,
            verbosity=0
        )
        xgb_pat.fit(X_train_item, y_pat_train_item)
        y_pat_pred_item = xgb_pat.predict(X_test_item)
        
        mae_pat = mean_absolute_error(y_pat_test_item, y_pat_pred_item)
        rmse_pat = np.sqrt(mean_squared_error(y_pat_test_item, y_pat_pred_item))
        r2_pat = r2_score(y_pat_test_item, y_pat_pred_item)
        print(f"      MAE: ${mae_pat:.2f}  |  R²: {r2_pat:.4f}")
        
        # Save models
        item_type_safe = item_type.replace('/', '_')
        with open(f'{MODELS_DIR}/xgb_insurance_{item_type_safe}.pkl', 'wb') as f:
            pickle.dump(xgb_ins, f)
        with open(f'{MODELS_DIR}/xgb_patient_{item_type_safe}.pkl', 'wb') as f:
            pickle.dump(xgb_pat, f)
        
        # Store results
        results[f'{item_type}_Insurance'] = {'MAE': mae_ins, 'RMSE': rmse_ins, 'R2': r2_ins}
        results[f'{item_type}_Patient'] = {'MAE': mae_pat, 'RMSE': rmse_pat, 'R2': r2_pat}
        
        item_type_models[item_type] = {
            'insurance_model': xgb_ins,
            'patient_model': xgb_pat
        }
else:
    print("\n[7/8] Skipping item-type specific models (disabled)")

# =============================================================================
# 8. SAVE ARTIFACTS
# =============================================================================
print("\n[8/8] Saving models and results...")

# Save encoders and scaler
with open(f'{MODELS_DIR}/label_encoders.pkl', 'wb') as f:
    pickle.dump(label_encoders, f)
with open(f'{MODELS_DIR}/scaler.pkl', 'wb') as f:
    pickle.dump(scaler, f)

# Save feature configuration
with open(f'{MODELS_DIR}/feature_config.json', 'w') as f:
    json.dump({
        'categorical_features': categorical_features,
        'numerical_features': numerical_features,
        'all_features': all_features,
        'item_types_trained': ITEM_TYPES_TO_TRAIN if TRAIN_SEPARATE_MODELS else []
    }, f, indent=2)

# Save results
results_df = pd.DataFrame(results).T
results_df.to_csv(f'{RESULTS_DIR}/model_results.csv')

# Save detailed summary
with open(f'{RESULTS_DIR}/training_summary.txt', 'w') as f:
    f.write(f"Item-Level Model Training Summary\n")
    f.write(f"Generated: {datetime.now().strftime('%Y-%m-%d %H:%M:%S')}\n")
    f.write("="*70 + "\n\n")
    f.write(f"Training Data: {len(X_train):,} samples\n")
    f.write(f"Test Data: {len(X_test):,} samples\n")
    f.write(f"Features: {len(all_features)}\n")
    f.write(f"Item Types: {', '.join(ITEM_TYPES_TO_TRAIN)}\n\n")
    f.write("Model Results:\n")
    f.write(results_df.to_string())

print(f"  ✓ Saved models to {MODELS_DIR}/")
print(f"  ✓ Saved results to {RESULTS_DIR}/")

# =============================================================================
# SUMMARY
# =============================================================================
print("\n" + "="*70)
print("  TRAINING COMPLETE!")
print("="*70)
print("\nModel Performance Summary:")
print(results_df.to_string())
print("\nFiles created:")
print(f"  - {MODELS_DIR}/xgb_insurance_unified.pkl")
print(f"  - {MODELS_DIR}/xgb_patient_unified.pkl")
if TRAIN_SEPARATE_MODELS:
    print(f"  - Item-specific models for: {', '.join(ITEM_TYPES_TO_TRAIN)}")
print(f"  - {MODELS_DIR}/label_encoders.pkl, scaler.pkl")
print(f"  - {RESULTS_DIR}/model_results.csv")
print("="*70)
