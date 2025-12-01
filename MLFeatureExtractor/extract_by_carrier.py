"""
Extract item-level features BY CARRIER for carrier-specific ML models

This approach builds separate datasets for each major carrier, enabling
highly accurate carrier-specific predictions since each carrier has unique:
- Coverage patterns
- Benefit structures  
- Copay policies
- Allowed amounts

Strategy:
1. Identify top carriers (by claim volume)
2. Extract data for each carrier separately
3. Build carrier-specific ML models with 90%+ accuracy
"""

import pandas as pd
import numpy as np
import pymssql
import json
import os
from datetime import datetime

# Database connection
DB_CONFIG = {
    'server': 'USAWSSTGWALDB20.awsnonprod.local',
    'database': 'blink_copy',
    'user': 'ai_ml',
    'password': 'Eyefinity@2025'
}

def create_connection():
    """Create database connection"""
    try:
        conn = pymssql.connect(
            server=DB_CONFIG['server'],
            user=DB_CONFIG['user'],
            password=DB_CONFIG['password'],
            database=DB_CONFIG['database']
        )
        print("✅ Connected to database")
        return conn
    except Exception as e:
        print(f"❌ Error connecting: {e}")
        raise

def get_top_carriers(conn, min_claims=1000, start_date='2024-01-01'):
    """Get list of top carriers by claim volume"""
    print(f"\n📊 Finding carriers with >{min_claims:,} claims (since {start_date})...")
    
    query = f"""
    SELECT 
        bcd.CarrierName,
        COUNT(DISTINCT bc.ClaimId) AS ClaimCount,
        COUNT(*) AS ItemCount
    FROM BillingClaim bc WITH (NOLOCK)
    INNER JOIN BillingClaimData bcd WITH (NOLOCK) 
        ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
    INNER JOIN BillingClaimLineItem li WITH (NOLOCK) 
        ON li.ClaimId = bc.ClaimId
    INNER JOIN BillingLineDetails bld WITH (NOLOCK) 
        ON bld.LineItemId = li.LineItemId AND bld.IsCurrent = 1
    INNER JOIN InvoiceDet invd WITH (NOLOCK) 
        ON invd.OrderNum = li.OrderNum 
        AND invd.LineNum = li.InvoiceDetailLineNum
    INNER JOIN InvoiceInsuranceDet iid WITH (NOLOCK) 
        ON iid.InvoiceDetailID = invd.ID
    WHERE bc.ServiceDate >= '{start_date}'
        AND bcd.CarrierName IS NOT NULL
        AND li.CurrentState = 'Fully Paid'
        AND iid.Retail > 0
    GROUP BY bcd.CarrierName
    HAVING COUNT(DISTINCT bc.ClaimId) >= {min_claims}
    ORDER BY ClaimCount DESC
    """
    
    df = pd.read_sql(query, conn)
    print(f"✅ Found {len(df)} carriers with sufficient data:")
    for idx, row in df.head(20).iterrows():
        print(f"   {idx+1}. {row['CarrierName']}: {row['ClaimCount']:,} claims, {row['ItemCount']:,} items")
    
    return df

def extract_carrier_data(conn, carrier_name, limit=None, start_date='2023-01-01'):
    """Extract item-level data for a specific carrier"""
    
    print(f"\n🔍 Extracting data for: {carrier_name}")
    print(f"   Date range: {start_date} to present")
    print(f"   Limit: {limit if limit else 'UNLIMITED'}")
    
    limit_clause = f"TOP {limit}" if limit else ""
    
    query = f"""
    SELECT {limit_clause}
        bc.ClaimId,
        li.LineItemId,
        li.OrderNum,
        invd.ID AS InvoiceDetailId,
        invd.ItemType AS ItemTypeId,
        invd.ItemID,
        iid.Retail AS RetailPrice,
        iid.Allowance AS AllowedAmount,
        iid.Copay AS CopayAmount,
        iid.Receivable AS BilledAmount,
        iid.Quantity,
        iid.Modifier1,
        iid.Modifier2,
        iid.Modifier3,
        iid.Modifier4,
        bld.ProcedureCode,
        bcd.CarrierName,
        bcd.PlanName,
        bcd.CarrierId,
        bcd.PlanId,
        bcd.OfficeNum,
        bc.CompanyID,
        bc.ServiceDate,
        li.ItemDescription
        
    FROM BillingClaim bc WITH (NOLOCK)
    INNER JOIN BillingClaimData bcd WITH (NOLOCK) 
        ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
    INNER JOIN BillingClaimLineItem li WITH (NOLOCK) 
        ON li.ClaimId = bc.ClaimId
    INNER JOIN BillingLineDetails bld WITH (NOLOCK) 
        ON bld.LineItemId = li.LineItemId AND bld.IsCurrent = 1
    INNER JOIN InvoiceDet invd WITH (NOLOCK) 
        ON invd.OrderNum = li.OrderNum 
        AND invd.LineNum = li.InvoiceDetailLineNum
    INNER JOIN InvoiceInsuranceDet iid WITH (NOLOCK) 
        ON iid.InvoiceDetailID = invd.ID
    
    WHERE bc.ServiceDate >= '{start_date}'
        AND bcd.CarrierName = '{carrier_name.replace("'", "''")}'
        AND li.CurrentState = 'Fully Paid'
        AND bld.ProcedureCode IS NOT NULL
        AND invd.ItemType IS NOT NULL
        AND iid.Retail > 0
        
    ORDER BY bc.ServiceDate DESC
    """
    
    import time
    start_time = time.time()
    
    df = pd.read_sql(query, conn)
    
    elapsed = time.time() - start_time
    print(f"   ✅ Extracted {len(df):,} items in {elapsed:.1f}s")
    print(f"   ✅ Unique claims: {df['ClaimId'].nunique():,}")
    
    return df

def engineer_features(df):
    """Add computed features"""
    
    print("   🔧 Engineering features...")
    
    # Item type mapping
    item_type_map = {
        1: 'Frame', 8: 'LensGroup', 9: 'LensBase', 10: 'MaterialAddon',
        11: 'StyleAddon', 12: 'ColorCoatAddon', 15: 'Coating',
        16: 'ExtrasTreatments', 2: 'Exam', 3: 'ContactLens'
    }
    df['ItemTypeName'] = df['ItemTypeId'].map(item_type_map).fillna('Other')
    
    # Target variables
    df['InsuranceBenefit'] = np.where(df['RetailPrice'] > 0, df['RetailPrice'] - df['BilledAmount'], 0)
    df['PatientResponsibility'] = df['BilledAmount']
    
    # Timing features
    df['ServiceYear'] = pd.to_datetime(df['ServiceDate']).dt.year
    df['ServiceMonth'] = pd.to_datetime(df['ServiceDate']).dt.month
    df['ServiceDayOfWeek'] = pd.to_datetime(df['ServiceDate']).dt.dayofweek + 1
    
    # Patient age
    df['PatientAge'] = (pd.to_datetime(df['ServiceDate']).dt.year - pd.to_datetime(df['PatientDob']).dt.year)
    df['PatientAge'] = df['PatientAge'].clip(0, 120).fillna(40)
    
    # Coverage rates
    df['BenefitCoverageRate'] = np.where(df['RetailPrice'] > 0, df['InsuranceBenefit'] / df['RetailPrice'], 0)
    df['PatientRespRate'] = np.where(df['RetailPrice'] > 0, df['PatientResponsibility'] / df['RetailPrice'], 0)
    
    # Complexity
    df['NumLineItems'] = df.groupby('ClaimId')['LineItemId'].transform('count')
    df['NumItemsInOrder'] = df.groupby('OrderNum')['InvoiceDetailId'].transform('count')
    
    # Clean up
    df['CompanyId'] = df['CompanyID'].astype(str).fillna('Unknown')
    df['OfficeNum'] = df['OfficeNum'].fillna('Unknown')
    df['PatientSex'] = df['PatientSex'].fillna('U')
    
    print(f"   ✅ Engineered features complete")
    
    return df

def clean_data(df):
    """Clean and validate data"""
    
    print("   🧹 Cleaning data...")
    initial = len(df)
    
    # Remove invalid records
    df = df[df['RetailPrice'] > 0]
    df = df[df['InsuranceBenefit'] >= 0]
    df = df[df['PatientResponsibility'] >= 0]
    
    removed = initial - len(df)
    if removed > 0:
        print(f"   ⚠️  Removed {removed:,} invalid records ({removed/initial*100:.1f}%)")
    
    print(f"   ✅ Clean dataset: {len(df):,} items")
    
    return df

def save_carrier_data(df, carrier_name, output_dir):
    """Save carrier-specific dataset"""
    
    # Create safe filename
    safe_name = carrier_name.replace(' ', '_').replace('-', '_').replace('/', '_')
    safe_name = ''.join(c for c in safe_name if c.isalnum() or c == '_')
    
    timestamp = datetime.now().strftime('%Y%m%d_%H%M%S')
    filename = f"{safe_name}_{timestamp}.csv"
    filepath = os.path.join(output_dir, filename)
    
    df.to_csv(filepath, index=False)
    
    # Get file size
    size_mb = os.path.getsize(filepath) / (1024 * 1024)
    
    print(f"   💾 Saved: {filename} ({size_mb:.1f} MB)")
    
    # Create summary
    summary = {
        'carrier_name': carrier_name,
        'timestamp': timestamp,
        'total_items': len(df),
        'unique_claims': df['ClaimId'].nunique(),
        'unique_plans': df['PlanName'].nunique(),
        'date_range': {
            'start': str(df['ServiceDate'].min()),
            'end': str(df['ServiceDate'].max())
        },
        'item_type_distribution': df['ItemTypeName'].value_counts().to_dict(),
        'avg_coverage': {
            'insurance_rate': float(df['BenefitCoverageRate'].mean()),
            'patient_rate': float(df['PatientRespRate'].mean())
        },
        'file_size_mb': size_mb
    }
    
    summary_file = filepath.replace('.csv', '_summary.json')
    with open(summary_file, 'w') as f:
        json.dump(summary, f, indent=2)
    
    return filepath, summary

def main():
    """Main execution"""
    
    print("=" * 70)
    print("CARRIER-SPECIFIC ITEM-LEVEL DATA EXTRACTION")
    print("=" * 70)
    
    # Configuration
    OUTPUT_DIR = "ml_data_by_carrier"
    MIN_CLAIMS = 2000  # Only carriers with 2K+ claims (lower threshold for 2024-2025)
    ITEMS_PER_CARRIER = None  # No limit - extract all 2024-2025 data per carrier
    START_DATE = '2024-01-01'  # Focus on 2024-2025 data only
    
    os.makedirs(OUTPUT_DIR, exist_ok=True)
    
    try:
        conn = create_connection()
        
        # Step 1: Get top carriers
        carriers_df = get_top_carriers(conn, min_claims=MIN_CLAIMS, start_date=START_DATE)
        
        print(f"\n{'='*70}")
        print(f"Will extract data for {len(carriers_df)} carriers")
        print(f"Date range: {START_DATE} to present")
        print(f"Items per carrier: {'ALL' if ITEMS_PER_CARRIER is None else f'{ITEMS_PER_CARRIER:,}'}")
        print(f"{'='*70}")
        
        # Step 2: Extract data for each carrier
        results = []
        
        for idx, row in carriers_df.iterrows():
            carrier = row['CarrierName']
            
            print(f"\n[{idx+1}/{len(carriers_df)}] Processing: {carrier}")
            
            # Extract
            df = extract_carrier_data(conn, carrier, limit=ITEMS_PER_CARRIER, start_date=START_DATE)
            
            if len(df) < 1000:
                print(f"   ⚠️  Skipping - insufficient data ({len(df)} items)")
                continue
            
            # Engineer features
            df = engineer_features(df)
            
            # Clean
            df = clean_data(df)
            
            if len(df) < 500:
                print(f"   ⚠️  Skipping - too few items after cleaning ({len(df)} items)")
                continue
            
            # Save
            filepath, summary = save_carrier_data(df, carrier, OUTPUT_DIR)
            results.append(summary)
            
            print(f"   ✅ Complete - {len(df):,} items saved")
        
        conn.close()
        
        # Final summary
        print(f"\n{'='*70}")
        print("EXTRACTION COMPLETE")
        print(f"{'='*70}")
        print(f"✅ Processed {len(results)} carriers")
        print(f"✅ Total items: {sum(r['total_items'] for r in results):,}")
        print(f"✅ Files saved to: {OUTPUT_DIR}/")
        
        # Save manifest
        manifest_file = os.path.join(OUTPUT_DIR, 'extraction_manifest.json')
        with open(manifest_file, 'w') as f:
            json.dump({
                'extraction_date': datetime.now().isoformat(),
                'carriers_processed': len(results),
                'total_items': sum(r['total_items'] for r in results),
                'carriers': results
            }, f, indent=2)
        
        print(f"✅ Manifest saved: {manifest_file}")
        
        print(f"\n📊 Top Carriers by Items:")
        for r in sorted(results, key=lambda x: x['total_items'], reverse=True)[:10]:
            print(f"   {r['carrier_name']}: {r['total_items']:,} items")
        
    except Exception as e:
        print(f"\n❌ Error: {e}")
        import traceback
        traceback.print_exc()
        raise

if __name__ == "__main__":
    main()
