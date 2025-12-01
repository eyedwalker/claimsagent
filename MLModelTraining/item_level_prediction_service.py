#!/usr/bin/env python3
"""
Item-Level Payment Prediction Service
======================================

Flask API that predicts insurance benefits and patient responsibility
for individual items (Frames, Lenses, Coatings, etc.)
"""

from flask import Flask, request, jsonify
from flask_cors import CORS
import pickle
import pandas as pd
import numpy as np
from datetime import datetime
from pathlib import Path
import json

app = Flask(__name__)
CORS(app)

MODELS_DIR = 'models/item_level'

print("="*70)
print("  ITEM-LEVEL PAYMENT PREDICTION SERVICE")
print("="*70)
print("\nLoading models...")

try:
    # Load unified models
    with open(f'{MODELS_DIR}/xgb_insurance_unified.pkl', 'rb') as f:
        insurance_model_unified = pickle.load(f)
    with open(f'{MODELS_DIR}/xgb_patient_unified.pkl', 'rb') as f:
        patient_model_unified = pickle.load(f)
    
    with open(f'{MODELS_DIR}/label_encoders.pkl', 'rb') as f:
        label_encoders = pickle.load(f)
    with open(f'{MODELS_DIR}/scaler.pkl', 'rb') as f:
        scaler = pickle.load(f)
    
    with open(f'{MODELS_DIR}/feature_config.json', 'r') as f:
        feature_config = json.load(f)
    
    print("✓ Loaded unified models")
    
    # Load item-type specific models
    item_specific_models = {}
    item_types = ['Frame', 'LensBase', 'MaterialAddon', 'ColorCoatAddon', 'Coating']
    
    for item_type in item_types:
        ins_path = f'{MODELS_DIR}/xgb_insurance_{item_type}.pkl'
        pat_path = f'{MODELS_DIR}/xgb_patient_{item_type}.pkl'
        
        if Path(ins_path).exists() and Path(pat_path).exists():
            with open(ins_path, 'rb') as f:
                ins_model = pickle.load(f)
            with open(pat_path, 'rb') as f:
                pat_model = pickle.load(f)
            
            item_specific_models[item_type] = {
                'insurance': ins_model,
                'patient': pat_model
            }
            print(f"✓ Loaded {item_type} specific models")
    
    print(f"\n✓ Service ready with {len(item_specific_models)} item-type models")
    
except Exception as e:
    print(f"❌ Error loading models: {e}")
    raise

def prepare_features(item_data, carrier, plan, patient_age, patient_sex, service_date):
    """
    Prepare features for a single item prediction
    """
    
    # Parse service date
    if isinstance(service_date, str):
        service_date = datetime.strptime(service_date, '%Y-%m-%d')
    
    # Create feature dictionary
    features = {
        'CarrierName': carrier,
        'ItemTypeName': item_data.get('item_type', 'Other'),
        'PatientSex': patient_sex or 'U',
        'RetailPrice': float(item_data.get('retail_price', 0)),
        'AllowedAmount': float(item_data.get('allowed_amount', 0)),
        'PatientAge': int(patient_age) if patient_age else 40,
        'ServiceMonth': service_date.month,
        'ServiceDayOfWeek': service_date.isoweekday(),
        'HasModifiers': 0,
        'NumModifiers': 0,
        'NumLineItems': item_data.get('num_line_items', 1),
        'NumItemsInOrder': item_data.get('num_items', 1),
        'IsWeekend': 1 if service_date.weekday() >= 5 else 0,
        'IsQ4': 1 if service_date.month in [10, 11, 12] else 0,
        'IsLensRelated': 1 if item_data.get('item_type') in ['LensBase', 'MaterialAddon', 'StyleAddon'] else 0,
        'IsCoatingRelated': 1 if item_data.get('item_type') in ['ColorCoatAddon', 'Coating', 'ExtrasTreatments'] else 0
    }
    
    # Age group
    age = features['PatientAge']
    if age <= 18:
        age_group = '0-18'
    elif age <= 35:
        age_group = '19-35'
    elif age <= 50:
        age_group = '36-50'
    elif age <= 65:
        age_group = '51-65'
    else:
        age_group = '65+'
    features['AgeGroup'] = age_group
    
    # Add historical stats if available (use defaults)
    if 'AvgBenefitCoverageRate' in feature_config['numerical_features']:
        features['AvgBenefitCoverageRate'] = 0.75
        features['AvgPatientRespRate'] = 0.25
        features['AvgInsuranceBenefit'] = features['RetailPrice'] * 0.75
        features['AvgPatientResp'] = features['RetailPrice'] * 0.25
        features['AvgRetailPrice'] = features['RetailPrice']
    
    return features

def encode_and_scale_features(features_dict):
    """
    Encode categorical features and scale numerical features
    """
    
    # Create DataFrame
    df = pd.DataFrame([features_dict])
    
    # Encode categorical features
    for col in feature_config['categorical_features']:
        if col in label_encoders and col in df.columns:
            try:
                df[col] = label_encoders[col].transform(df[col].astype(str))
            except ValueError:
                # Unknown category, use most common
                df[col] = 0
    
    # Scale numerical features
    numerical_cols = [f for f in feature_config['numerical_features'] if f in df.columns]
    if numerical_cols:
        df[numerical_cols] = scaler.transform(df[numerical_cols])
    
    # Ensure all features are present
    all_features = feature_config['all_features']
    for feat in all_features:
        if feat not in df.columns:
            df[feat] = 0
    
    return df[all_features]

@app.route('/api/predict/items', methods=['POST'])
def predict_items():
    """
    Predict insurance benefits and patient responsibility for each item
    """
    
    try:
        data = request.json
        
        # Extract common parameters
        carrier = data.get('carrier', 'Unknown')
        plan = data.get('plan', 'Unknown')
        patient_age = data.get('patient_age', 40)
        patient_sex = data.get('patient_sex', 'U')
        service_date = data.get('service_date', datetime.now().strftime('%Y-%m-%d'))
        items = data.get('items', [])
        
        if not items:
            return jsonify({'error': 'No items provided'}), 400
        
        predictions = []
        total_retail = 0
        total_insurance = 0
        total_patient = 0
        
        for item in items:
            item_type = item.get('item_type', 'Other')
            retail_price = float(item.get('retail_price', 0))
            
            # Prepare features
            features = prepare_features(
                item, carrier, plan, patient_age, patient_sex, service_date
            )
            
            # Encode and scale
            X = encode_and_scale_features(features)
            
            # Select model (item-specific if available, otherwise unified)
            if item_type in item_specific_models:
                ins_pred = item_specific_models[item_type]['insurance'].predict(X)[0]
                pat_pred = item_specific_models[item_type]['patient'].predict(X)[0]
                model_used = f'{item_type}_specific'
            else:
                ins_pred = insurance_model_unified.predict(X)[0]
                pat_pred = patient_model_unified.predict(X)[0]
                model_used = 'unified'
            
            # Ensure non-negative and reasonable predictions
            ins_pred = max(0, min(ins_pred, retail_price))
            pat_pred = max(0, min(pat_pred, retail_price))
            
            # Adjust if sum exceeds retail
            total_pred = ins_pred + pat_pred
            if total_pred > retail_price:
                ratio = retail_price / total_pred
                ins_pred *= ratio
                pat_pred *= ratio
            
            # Calculate confidence (simplified)
            confidence = 0.85 if model_used.endswith('_specific') else 0.75
            
            predictions.append({
                'item_type': item_type,
                'item_name': item.get('item_name', ''),
                'retail_price': round(retail_price, 2),
                'predicted_insurance_benefit': round(ins_pred, 2),
                'predicted_patient_responsibility': round(pat_pred, 2),
                'predicted_copay': round(item.get('copay', 0), 2),
                'model_used': model_used,
                'confidence': confidence
            })
            
            total_retail += retail_price
            total_insurance += ins_pred
            total_patient += pat_pred
        
        response = {
            'carrier': carrier,
            'plan': plan,
            'predictions': predictions,
            'summary': {
                'total_retail': round(total_retail, 2),
                'total_insurance_benefit': round(total_insurance, 2),
                'total_patient_responsibility': round(total_patient, 2),
                'total_patient_balance_due': round(total_patient, 2)
            },
            'timestamp': datetime.now().isoformat()
        }
        
        return jsonify(response)
    
    except Exception as e:
        return jsonify({'error': str(e)}), 500

@app.route('/api/health', methods=['GET'])
def health_check():
    """Health check endpoint"""
    return jsonify({
        'status': 'healthy',
        'models_loaded': {
            'unified': True,
            'item_specific': list(item_specific_models.keys())
        },
        'timestamp': datetime.now().isoformat()
    })

@app.route('/api/carriers', methods=['GET'])
def get_carriers():
    """Get list of known carriers"""
    carriers = list(label_encoders['CarrierName'].classes_)
    return jsonify({'carriers': carriers})

@app.route('/api/item-types', methods=['GET'])
def get_item_types():
    """Get list of supported item types"""
    item_types = list(label_encoders['ItemTypeName'].classes_)
    return jsonify({'item_types': item_types})

if __name__ == '__main__':
    print("\n" + "="*70)
    print("  Starting Item-Level Prediction Service")
    print("  Listening on: http://localhost:5001")
    print("="*70)
    print("\nAPI Endpoints:")
    print("  POST /api/predict/items  - Predict insurance/patient for items")
    print("  GET  /api/health         - Health check")
    print("  GET  /api/carriers       - List carriers")
    print("  GET  /api/item-types     - List item types")
    print("\n")
    
    app.run(host='0.0.0.0', port=5001, debug=False)
