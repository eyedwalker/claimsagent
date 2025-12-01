"""
View training data for a specific carrier model
Usage: python view_carrier_data.py CARRIER_NAME
"""

import pandas as pd
import pickle
import sys
import os
from pathlib import Path

def view_carrier_data(carrier_name):
    """View training data statistics for a carrier"""
    
    models_dir = Path(__file__).parent / 'models' / 'carrier_specific'
    
    # Check if carrier files exist
    insurance_model = models_dir / f'{carrier_name}_insurance.pkl'
    features_file = models_dir / f'{carrier_name}_features.json'
    
    if not insurance_model.exists():
        print(f"❌ Model not found for {carrier_name}")
        print(f"   Looking for: {insurance_model}")
        return
    
    # Load features metadata
    import json
    if features_file.exists():
        with open(features_file, 'r') as f:
            features_data = json.load(f)
    else:
        features_data = {}
    
    print(f"\n{'='*70}")
    print(f"  {carrier_name} - MODEL TRAINING DATA")
    print(f"{'='*70}\n")
    
    # Display model info from results CSV
    results_file = Path(__file__).parent / 'results' / 'carrier_model_results.csv'
    if results_file.exists():
        df = pd.read_csv(results_file)
        carrier_row = df[df['Carrier'] == carrier_name]
        
        if not carrier_row.empty:
            row = carrier_row.iloc[0]
            print(f"📊 **Model Information:**")
            print(f"   Carrier: {carrier_name}")
            print(f"   Total Claims: {row['ClaimCount']:,.0f}")
            print(f"   Training Set: {row['TrainCount']:,.0f} ({row['TrainCount']/row['ClaimCount']*100:.1f}%)")
            print(f"   Test Set: {row['TestCount']:,.0f} ({row['TestCount']/row['ClaimCount']*100:.1f}%)")
            
            print(f"\n📈 **Model Performance:**")
            print(f"   Insurance Prediction:")
            print(f"      MAE: ${row['Ins_MAE']:.2f}")
            print(f"      RMSE: ${row['Ins_RMSE']:.2f}")
            print(f"      R²: {row['Ins_R2']:.4f} ({row['Ins_R2']*100:.1f}%)")
            print(f"   Patient Prediction:")
            print(f"      MAE: ${row['Pat_MAE']:.2f}")
            print(f"      RMSE: ${row['Pat_RMSE']:.2f}")
            print(f"      R²: {row['Pat_R2']:.4f} ({row['Pat_R2']*100:.1f}%)")
    
    # Feature metadata
    if features_data:
        print(f"\n🔍 **Feature Information:**")
        if 'feature_names' in features_data:
            print(f"   Total Features: {len(features_data['feature_names'])}")
        if 'numeric_features' in features_data:
            print(f"   Numeric Features: {len(features_data['numeric_features'])}")
        if 'categorical_features' in features_data:
            print(f"   Categorical Features: {len(features_data['categorical_features'])}")
    
    # Model files
    print(f"\n📁 **Model Files:**")
    for file_type in ['insurance', 'patient', 'scaler', 'encoders', 'features']:
        file_path = models_dir / f'{carrier_name}_{file_type}.{"json" if file_type == "features" else "pkl"}'
        if file_path.exists():
            size_mb = file_path.stat().st_size / (1024 * 1024)
            print(f"   ✅ {file_type:15s} ({size_mb:.2f} MB)")
        else:
            print(f"   ❌ {file_type:15s} (missing)")
    
    print(f"\n{'='*70}\n")

def list_available_carriers():
    """List all available carrier models"""
    models_dir = Path(__file__).parent / 'models' / 'carrier_specific'
    
    if not models_dir.exists():
        print("❌ Models directory not found")
        return
    
    models = list(models_dir.glob('*_insurance.pkl'))
    
    if not models:
        print("❌ No carrier models found")
        return
    
    print(f"\n📋 **Available Carrier Models:**\n")
    carriers = []
    for model_path in sorted(models):
        carrier = model_path.stem.replace('_insurance', '')
        carriers.append(carrier)
        print(f"   • {carrier}")
    
    print(f"\n   Total: {len(carriers)} carriers")
    print(f"\n💡 Usage: python view_carrier_data.py <CARRIER_NAME>")
    print(f"   Example: python view_carrier_data.py AETNA\n")

if __name__ == '__main__':
    if len(sys.argv) < 2:
        list_available_carriers()
    else:
        carrier_name = ' '.join(sys.argv[1:]).upper()
        view_carrier_data(carrier_name)
