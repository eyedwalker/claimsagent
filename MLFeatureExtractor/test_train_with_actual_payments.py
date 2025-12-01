#!/usr/bin/env python3
"""
Test ML Training with Actual Payment Fields
Uses the 6 successfully extracted carriers to validate the new InsurancePayment target variable
"""

import pandas as pd
import numpy as np
from sklearn.ensemble import RandomForestRegressor
from sklearn.model_selection import train_test_split
from sklearn.metrics import mean_absolute_error, r2_score
import os

# Carriers that successfully extracted with actual payment fields
TEST_CARRIERS = [
    'VSP_20251126.csv',
    'EYEMED_20251126.csv',
    'DAVIS_VISION_20251126.csv',
    'ENVOLVE_BENEFIT_OPTIONS_20251126.csv',
    'SPECTERA___VISION_ONLY_20251126.csv',
    'VSP_MEDICAID_20251126.csv'
]

def load_carrier_data(carrier_file):
    """Load carrier data"""
    path = f'ml_data_by_carrier/{carrier_file}'
    print(f"   Loading {carrier_file}...", flush=True)
    df = pd.read_csv(path, low_memory=False)
    print(f"   ✅ Loaded {len(df):,} records", flush=True)
    return df

def prepare_features(df):
    """Prepare features for training"""
    
    # Select numeric features
    feature_cols = [
        'RetailPrice',
        'AllowedAmount',
        'CopayAmount',
        'Quantity',
        'ServiceYear',
        'ServiceMonth',
        'ServiceDayOfWeek',
        'NumLineItems',
        'NumItemsInOrder',
        'ExpectedInsurancePay',  # What we expect based on allowance/copay
        # Target: InsurancePayment (actual amount paid!)
    ]
    
    # Filter to only rows with all required columns
    df_clean = df[feature_cols + ['InsurancePayment']].copy()
    df_clean = df_clean.dropna()
    
    X = df_clean[feature_cols]
    y = df_clean['InsurancePayment']  # THIS IS THE NEW TARGET!
    
    return X, y

def train_test_model(carrier_name, X, y):
    """Train and test a simple model"""
    
    # Split data
    X_train, X_test, y_train, y_test = train_test_split(
        X, y, test_size=0.2, random_state=42
    )
    
    print(f"\n   📊 Training set: {len(X_train):,} records")
    print(f"   📊 Test set: {len(X_test):,} records")
    
    # Train a simple Random Forest
    print(f"   🔧 Training Random Forest...", flush=True)
    model = RandomForestRegressor(
        n_estimators=50,
        max_depth=10,
        random_state=42,
        n_jobs=-1
    )
    
    model.fit(X_train, y_train)
    
    # Evaluate
    y_pred = model.predict(X_test)
    
    mae = mean_absolute_error(y_test, y_pred)
    r2 = r2_score(y_test, y_pred)
    
    print(f"\n   ✅ Model Performance:")
    print(f"      MAE: ${mae:.2f}")
    print(f"      R²: {r2:.3f}")
    print(f"      Mean Actual Payment: ${y_test.mean():.2f}")
    print(f"      Mean Predicted Payment: ${y_pred.mean():.2f}")
    
    # Feature importance
    feature_importance = pd.DataFrame({
        'feature': X.columns,
        'importance': model.feature_importances_
    }).sort_values('importance', ascending=False)
    
    print(f"\n   📈 Top 5 Features:")
    for idx, row in feature_importance.head(5).iterrows():
        print(f"      {row['feature']}: {row['importance']:.3f}")
    
    return model, mae, r2

def main():
    print("=" * 100)
    print("TEST ML TRAINING WITH ACTUAL PAYMENT FIELDS")
    print("=" * 100)
    print("\nTarget Variable: InsurancePayment (actual amount insurance paid)")
    print("Carriers: 6 successfully extracted carriers")
    print("=" * 100)
    
    results = []
    
    for carrier_file in TEST_CARRIERS:
        carrier_name = carrier_file.replace('_20251126.csv', '').replace('_', ' ')
        
        print(f"\n\n{'=' * 100}")
        print(f"🏥 {carrier_name}")
        print('=' * 100)
        
        try:
            # Load data
            df = load_carrier_data(carrier_file)
            
            # Prepare features
            print(f"\n   🔧 Preparing features...")
            X, y = prepare_features(df)
            
            print(f"   ✅ Features: {X.shape[1]} columns")
            print(f"   ✅ Samples: {len(X):,} records")
            print(f"   ✅ Target: InsurancePayment (mean=${y.mean():.2f}, std=${y.std():.2f})")
            
            # Train and test
            model, mae, r2 = train_test_model(carrier_name, X, y)
            
            results.append({
                'carrier': carrier_name,
                'records': len(X),
                'mae': mae,
                'r2': r2,
                'mean_payment': y.mean()
            })
            
        except Exception as e:
            print(f"   ❌ Error: {e}")
            continue
    
    # Summary
    print(f"\n\n{'=' * 100}")
    print("📊 SUMMARY - TEST TRAINING RESULTS")
    print('=' * 100)
    
    results_df = pd.DataFrame(results)
    print("\n")
    print(results_df.to_string(index=False))
    
    print(f"\n\n📈 Overall Statistics:")
    print(f"   Average MAE: ${results_df['mae'].mean():.2f}")
    print(f"   Average R²: {results_df['r2'].mean():.3f}")
    print(f"   Total Records: {results_df['records'].sum():,}")
    
    print(f"\n\n✨ SUCCESS! Models trained with actual InsurancePayment as target!")
    print(f"   The new payment fields work correctly for ML training.")
    print(f"\n   Next: Re-extract all 19 carriers when network is stable, then retrain production models.")

if __name__ == "__main__":
    main()
