"""
Split existing unified dataset by carrier for carrier-specific training

This is much faster than re-querying the database - we already have 800K items!
Simply split them by carrier and save separate files.
"""

import pandas as pd
import numpy as np
import os
import json
from datetime import datetime

def split_by_carrier(input_file, output_dir, min_items=5000):
    """Split unified dataset by carrier"""
    
    print("=" * 70)
    print("SPLIT DATASET BY CARRIER")
    print("=" * 70)
    
    print(f"\n📂 Loading unified dataset...")
    print(f"   File: {input_file}")
    
    df = pd.read_csv(input_file, low_memory=False)
    
    print(f"   ✓ Loaded {len(df):,} items")
    print(f"   ✓ Unique carriers: {df['CarrierName'].nunique()}")
    
    # Get carrier counts
    carrier_counts = df['CarrierName'].value_counts()
    
    print(f"\n📊 Carrier Distribution:")
    print(f"   Total carriers: {len(carrier_counts)}")
    print(f"   Carriers with >{min_items:,} items: {(carrier_counts >= min_items).sum()}")
    
    # Filter to carriers with enough data
    valid_carriers = carrier_counts[carrier_counts >= min_items].index.tolist()
    
    print(f"\n🎯 Will create datasets for {len(valid_carriers)} carriers")
    print(f"\n{'Carrier':<40} {'Items':>10}")
    print("-" * 52)
    for carrier in valid_carriers[:20]:
        count = carrier_counts[carrier]
        print(f"{carrier:<40} {count:>10,}")
    
    if len(valid_carriers) > 20:
        print(f"   ... and {len(valid_carriers) - 20} more")
    
    # Create output directory
    os.makedirs(output_dir, exist_ok=True)
    
    # Split and save
    print(f"\n💾 Saving carrier-specific datasets...")
    
    results = []
    
    for idx, carrier in enumerate(valid_carriers, 1):
        # Get carrier data
        carrier_df = df[df['CarrierName'] == carrier].copy()
        
        # Create safe filename
        safe_name = carrier.replace(' ', '_').replace('-', '_').replace('/', '_')
        safe_name = ''.join(c for c in safe_name if c.isalnum() or c == '_')
        
        timestamp = datetime.now().strftime('%Y%m%d')
        filename = f"{safe_name}_{timestamp}.csv"
        filepath = os.path.join(output_dir, filename)
        
        # Save
        carrier_df.to_csv(filepath, index=False)
        
        # File size
        size_mb = os.path.getsize(filepath) / (1024 * 1024)
        
        # Summary
        summary = {
            'carrier_name': carrier,
            'timestamp': timestamp,
            'total_items': len(carrier_df),
            'unique_claims': carrier_df['ClaimId'].nunique(),
            'unique_plans': carrier_df['PlanName'].nunique() if 'PlanName' in carrier_df.columns else 0,
            'date_range': {
                'start': str(carrier_df['ServiceDate'].min()) if 'ServiceDate' in carrier_df.columns else 'N/A',
                'end': str(carrier_df['ServiceDate'].max()) if 'ServiceDate' in carrier_df.columns else 'N/A'
            },
            'item_type_distribution': carrier_df['ItemTypeName'].value_counts().to_dict() if 'ItemTypeName' in carrier_df.columns else {},
            'avg_coverage': {
                'insurance_rate': float(carrier_df['BenefitCoverageRate'].mean()) if 'BenefitCoverageRate' in carrier_df.columns else 0,
                'patient_rate': float(carrier_df['PatientRespRate'].mean()) if 'PatientRespRate' in carrier_df.columns else 0
            },
            'file_size_mb': size_mb
        }
        
        # Save summary
        summary_file = filepath.replace('.csv', '_summary.json')
        with open(summary_file, 'w') as f:
            json.dump(summary, f, indent=2)
        
        results.append(summary)
        
        print(f"   [{idx}/{len(valid_carriers)}] {carrier[:35]:<35} → {len(carrier_df):>8,} items ({size_mb:>6.1f} MB)")
    
    # Save manifest
    manifest = {
        'split_date': datetime.now().isoformat(),
        'source_file': input_file,
        'total_items': len(df),
        'carriers_created': len(results),
        'min_items_threshold': min_items,
        'carriers': results
    }
    
    manifest_file = os.path.join(output_dir, 'split_manifest.json')
    with open(manifest_file, 'w') as f:
        json.dump(manifest, f, indent=2)
    
    # Final summary
    print(f"\n{'='*70}")
    print("SPLIT COMPLETE")
    print(f"{'='*70}")
    print(f"✅ Created {len(results)} carrier datasets")
    print(f"✅ Total items: {sum(r['total_items'] for r in results):,}")
    print(f"✅ Files saved to: {output_dir}/")
    print(f"✅ Manifest: {manifest_file}")
    
    print(f"\n📊 Top 10 Carriers by Volume:")
    for r in sorted(results, key=lambda x: x['total_items'], reverse=True)[:10]:
        print(f"   {r['carrier_name']:<40} {r['total_items']:>10,} items")
    
    return results

def main():
    # Configuration
    INPUT_FILE = "ml_data_item_level/item_level_features_20251125_101849.csv"
    OUTPUT_DIR = "ml_data_by_carrier"
    MIN_ITEMS = 5000  # Minimum items per carrier for training
    
    if not os.path.exists(INPUT_FILE):
        print(f"❌ Input file not found: {INPUT_FILE}")
        print(f"   Run extract_item_level_features.py first!")
        return
    
    results = split_by_carrier(INPUT_FILE, OUTPUT_DIR, min_items=MIN_ITEMS)
    
    print(f"\n✨ Next step: Train carrier-specific models")
    print(f"   cd ../MLModelTraining")
    print(f"   python3 train_by_carrier.py")

if __name__ == "__main__":
    main()
