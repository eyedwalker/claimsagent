#!/usr/bin/env python3
"""
ML Prediction Service - Flask API
Serves trained ML models for claim payment prediction
"""

from flask import Flask, request, jsonify
from flask_cors import CORS
import pandas as pd
import pickle
import numpy as np
from sklearn.preprocessing import LabelEncoder
from pathlib import Path
import json

app = Flask(__name__)
CORS(app)  # Enable CORS for all routes

# Global variables to store loaded models
models = {}  # General models
carrier_models = {}  # Carrier-specific models
encoders = {}
scaler = None
feature_config = None

def load_models():
    """Load all trained models and preprocessing objects"""
    global models, carrier_models, encoders, scaler, feature_config
    
    print("Loading trained ML models...")
    
    try:
        # Load general models
        with open('models/xgb_insurance.pkl', 'rb') as f:
            models['insurance'] = pickle.load(f)
        
        with open('models/xgb_patient.pkl', 'rb') as f:
            models['patient'] = pickle.load(f)
        
        # Load general preprocessing objects
        with open('models/label_encoders.pkl', 'rb') as f:
            encoders = pickle.load(f)
        
        with open('models/scaler.pkl', 'rb') as f:
            scaler = pickle.load(f)
        
        # Load feature configuration
        with open('models/feature_config.json', 'r') as f:
            feature_config = json.load(f)
        
        print("✓ General models loaded successfully")
        print(f"  - Insurance payment model: XGBoost")
        print(f"  - Patient payment model: XGBoost")
        print(f"  - Features: {len(feature_config['all_features'])}")
        
        # Load carrier-specific models
        print("\nLoading carrier-specific models...")
        carrier_models_dir = Path('models/carrier_specific')
        
        if carrier_models_dir.exists():
            carrier_files = list(carrier_models_dir.glob('*_insurance.pkl'))
            print(f"  Found {len(carrier_files)} carrier-specific models")
            
            for carrier_file in carrier_files:
                carrier_name = carrier_file.stem.replace('_insurance', '').replace('_', ' ').upper()
                
                try:
                    # Load insurance model
                    with open(carrier_file, 'rb') as f:
                        ins_model = pickle.load(f)
                    
                    # Load patient model
                    pat_file = carrier_models_dir / f"{carrier_file.stem.replace('_insurance', '_patient')}.pkl"
                    with open(pat_file, 'rb') as f:
                        pat_model = pickle.load(f)
                    
                    # Load encoders
                    enc_file = carrier_models_dir / f"{carrier_file.stem.replace('_insurance', '_encoders')}.pkl"
                    with open(enc_file, 'rb') as f:
                        carrier_encoders = pickle.load(f)
                    
                    # Load scaler
                    scaler_file = carrier_models_dir / f"{carrier_file.stem.replace('_insurance', '_scaler')}.pkl"
                    with open(scaler_file, 'rb') as f:
                        carrier_scaler = pickle.load(f)
                    
                    # Load features
                    feat_file = carrier_models_dir / f"{carrier_file.stem.replace('_insurance', '_features')}.json"
                    with open(feat_file, 'r') as f:
                        carrier_features = json.load(f)['features']
                    
                    carrier_models[carrier_name] = {
                        'insurance': ins_model,
                        'patient': pat_model,
                        'encoders': carrier_encoders,
                        'scaler': carrier_scaler,
                        'features': carrier_features
                    }
                    
                except Exception as e:
                    print(f"  ⚠️  Failed to load {carrier_name}: {e}")
            
            print(f"  ✓ Loaded {len(carrier_models)} carrier-specific models")
            print(f"\n📋 Carrier models available for:")
            for carrier in sorted(list(carrier_models.keys())[:10]):
                print(f"     - {carrier}")
            if len(carrier_models) > 10:
                print(f"     ... and {len(carrier_models) - 10} more")
        else:
            print("  ℹ️  No carrier-specific models found, using general models only")
        
    except Exception as e:
        print(f"Error loading models: {e}")
        raise

@app.route('/health', methods=['GET'])
def health_check():
    """Health check endpoint"""
    return jsonify({
        'status': 'healthy',
        'models_loaded': len(models) > 0
    })

@app.route('/api/predict', methods=['POST'])
def predict():
    """
    Predict insurance and patient payments for a list of claims
    
    Expected JSON format:
    [
        {
            "ClaimId": 123,
            "LineItemId": 456,
            "CarrierName": "VSP",
            "ProcedureCode": "92014",
            "PatientAge": 45,
            "PatientSex": "M",
            "ServiceDayOfWeek": 3,
            "ServiceMonth": 10,
            "HasAdjustment": false,
            "AvgFinalInsPayment": 100.00,
            ...
        },
        ...
    ]
    """
    try:
        # Parse request
        raw_data = request.get_data(as_text=True)
        print("\n" + "="*70)
        print("📥 RAW REQUEST DATA:")
        print(raw_data[:500])  # First 500 chars
        print("="*70)
        
        claims = request.get_json()
        
        print("\n" + "="*70)
        print("📥 RECEIVED ML PREDICTION REQUEST")
        print("="*70)
        print(f"Type: {type(claims)}")
        print(f"Data: {claims}")
        
        if not claims:
            print("❌ ERROR: No claims data provided")
            return jsonify({'error': 'No claims data provided'}), 400
        
        print(f"📊 Number of line items: {len(claims) if isinstance(claims, list) else 1}")
        
        # Validate that we have actual data (not empty strings)
        if isinstance(claims, list) and len(claims) > 0:
            first_claim = claims[0]
            print(f"🔍 First item data:")
            print(f"   - Carrier: {first_claim.get('CarrierName', 'MISSING')}")
            print(f"   - Procedure: {first_claim.get('ProcedureCode', 'MISSING')}")
            print(f"   - Patient Age: {first_claim.get('PatientAge', 'MISSING')}")
            print(f"   - Charge Amount: ${first_claim.get('ChargeAmount', 0)}")
            
            # Check if required fields are present and non-empty
            required_fields = ['CarrierName', 'ProcedureCode']
            missing_or_empty = [f for f in required_fields if not first_claim.get(f)]
            if missing_or_empty:
                print(f"❌ ERROR: Missing required fields: {missing_or_empty}")
                return jsonify({
                    'error': 'Invalid claim data',
                    'message': 'Required fields are missing or empty. Are you on a claim detail page?',
                    'missing_fields': missing_or_empty
                }), 400
        
        # Check if we have a carrier-specific model
        carrier_name = claims[0].get('CarrierName', '').upper().strip() if isinstance(claims, list) and len(claims) > 0 else None
        
        print(f"\n🔍 Checking for carrier-specific model: {carrier_name}")
        
        if carrier_name and carrier_name in carrier_models:
            print(f"✓ Using carrier-specific model for: {carrier_name}")
            results = predict_with_carrier_model(claims, carrier_models[carrier_name], carrier_name)
        else:
            print(f"ℹ️  Using general model (carrier-specific not found for: {carrier_name})")
            results = predict_with_general_model(claims)
        
        print("\n📤 RETURNING PREDICTIONS:")
        for i, result in enumerate(results):
            print(f"\nLine Item {i + 1}:")
            print(f"   - Predicted Insurance: ${result['PredictedInsPayment']:.2f}")
            print(f"   - Predicted Patient: ${result['PredictedPatPayment']:.2f}")
            print(f"   - Total Expected: ${(result['PredictedInsPayment'] + result['PredictedPatPayment']):.2f}")
            print(f"   - Confidence: {result['Confidence']*100:.0f}%")
        print("="*70 + "\n")
        
        return jsonify(results)
        
    except Exception as e:
        return jsonify({'error': str(e)}), 500

def predict_with_general_model(claims):
    """Make predictions using the general model"""
    print("\n🔧 Processing features with general model...")
    
    # Convert to DataFrame
    df = pd.DataFrame(claims)
    
    # Prepare features
    X = prepare_features_general(df)
    print(f"✓ Features prepared: {X.shape[1]} features")
    
    print("\n🤖 Running ML predictions (general model)...")
    # Make predictions
    ins_predictions = models['insurance'].predict(X)
    pat_predictions = models['patient'].predict(X)
    print(f"✓ Predictions complete")
    
    # Build response
    results = []
    for i, claim in enumerate(claims):
        result = {
            'ClaimId': claim.get('ClaimId'),
            'LineItemId': claim.get('LineItemId'),
            'PredictedInsPayment': float(max(0, ins_predictions[i])),
            'PredictedPatPayment': float(max(0, pat_predictions[i])),
            'Confidence': 0.75,
            'Model': 'XGBoost (General)'
        }
        results.append(result)
    
    return results

def predict_with_carrier_model(claims, carrier_model, carrier_name):
    """Make predictions using a carrier-specific model (includes PlanName)"""
    print(f"\n🔧 Processing features with carrier-specific model ({carrier_name})...")
    
    # Convert to DataFrame
    df = pd.DataFrame(claims)
    
    # Prepare features using carrier-specific configuration
    X = prepare_features_carrier(df, carrier_model)
    print(f"✓ Features prepared: {X.shape[1]} features (includes PlanName)")
    
    print(f"\n🤖 Running ML predictions (carrier: {carrier_name})...")
    # Make predictions
    ins_predictions = carrier_model['insurance'].predict(X)
    pat_predictions = carrier_model['patient'].predict(X)
    print(f"✓ Predictions complete")
    
    # Build response
    results = []
    for i, claim in enumerate(claims):
        result = {
            'ClaimId': claim.get('ClaimId'),
            'LineItemId': claim.get('LineItemId'),
            'PredictedInsPayment': float(max(0, ins_predictions[i])),
            'PredictedPatPayment': float(max(0, pat_predictions[i])),
            'Confidence': 0.85,  # Higher confidence for carrier-specific models
            'Model': f'XGBoost ({carrier_name})'
        }
        results.append(result)
    
    return results

def prepare_features_carrier(df, carrier_model):
    """Prepare features for carrier-specific model (without CarrierName, with PlanName)"""
    
    # Create age groups
    df['AgeGroup'] = pd.cut(
        df['PatientAge'], 
        bins=[0, 18, 35, 50, 65, 100], 
        labels=['0-18', '19-35', '36-50', '51-65', '66+']
    )
    
    # Create timing features
    df['IsWeekend'] = df['ServiceDayOfWeek'].isin([1, 7]).astype(int)
    df['IsQ4'] = df['ServiceMonth'].isin([10, 11, 12]).astype(int)
    
    # ServiceYear feature (normalized)
    if 'ServiceYear' in df.columns:
        df['YearsSince2020'] = df['ServiceYear'] - 2020
    else:
        from datetime import datetime
        df['YearsSince2020'] = datetime.now().year - 2020
    
    # Fill missing values
    df['PatientAge'] = df['PatientAge'].fillna(df['PatientAge'].median())
    df['PatientSex'] = df['PatientSex'].fillna('U')
    df['PlanName'] = df['PlanName'].fillna('Unknown')
    
    # Encode categorical variables using carrier-specific encoders
    carrier_encoders = carrier_model['encoders']
    for col, le in carrier_encoders.items():
        if col in df.columns:
            df[col] = df[col].astype(str)
            # Handle unseen categories by mapping to first class
            df[col] = df[col].apply(lambda x: x if x in le.classes_ else le.classes_[0])
            df[col] = le.transform(df[col])
    
    # Get features in correct order (carrier-specific features)
    feature_cols = carrier_model['features']
    X = df[feature_cols].copy()
    
    # Fill missing numerical features with 0
    numerical_cols = [col for col in feature_cols if col not in carrier_encoders.keys()]
    for col in numerical_cols:
        if col in X.columns:
            X[col] = X[col].fillna(0)
    
    # Scale features using carrier-specific scaler
    carrier_scaler = carrier_model['scaler']
    X_scaled = carrier_scaler.transform(X)
    
    return X_scaled

def prepare_features_general(df):
    """Prepare features from raw claim data"""
    
    # Create age groups
    df['AgeGroup'] = pd.cut(
        df['PatientAge'], 
        bins=[0, 18, 35, 50, 65, 100], 
        labels=['0-18', '19-35', '36-50', '51-65', '66+']
    )
    
    # Create timing features
    df['IsWeekend'] = df['ServiceDayOfWeek'].isin([1, 7]).astype(int)
    df['IsQ4'] = df['ServiceMonth'].isin([10, 11, 12]).astype(int)
    
    # ServiceYear feature (normalized)
    if 'ServiceYear' in df.columns:
        df['YearsSince2020'] = df['ServiceYear'] - 2020
    else:
        # Default to current year if not provided
        from datetime import datetime
        df['YearsSince2020'] = datetime.now().year - 2020
    
    # Fill missing values
    df['PatientAge'].fillna(df['PatientAge'].median(), inplace=True)
    df['PatientSex'].fillna('U', inplace=True)
    
    # Encode categorical variables
    categorical_features = feature_config['categorical_features']
    for col in categorical_features:
        if col in df.columns:
            le = encoders.get(col)
            if le:
                # Handle unseen categories
                df[col] = df[col].astype(str)
                df[col] = df[col].apply(lambda x: x if x in le.classes_ else le.classes_[0])
                df[col] = le.transform(df[col])
    
    # Select features in correct order
    all_features = feature_config['all_features']
    X = df[all_features].copy()
    
    # Fill missing numerical features with 0
    numerical_features = feature_config['numerical_features']
    for col in numerical_features:
        if col in X.columns:
            X[col].fillna(0, inplace=True)
    
    # Scale numerical features
    X[numerical_features] = scaler.transform(X[numerical_features])
    
    return X

if __name__ == '__main__':
    import sys
    
    # Allow port to be specified via command line
    port = 5001  # Default to 5001 to avoid macOS AirPlay conflict
    if len(sys.argv) > 1:
        try:
            port = int(sys.argv[1])
        except ValueError:
            print(f"Invalid port: {sys.argv[1]}, using default 5001")
    
    print("="*70)
    print("  ML PREDICTION SERVICE")
    print("="*70)
    print()
    
    # Load models at startup
    load_models()
    
    print()
    print(f"Starting Flask server on http://localhost:{port}")
    print("Press CTRL+C to stop")
    print()
    
    app.run(host='0.0.0.0', port=port, debug=False)
