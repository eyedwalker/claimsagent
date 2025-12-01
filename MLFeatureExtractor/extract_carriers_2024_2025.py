"""
Fast carrier-specific extraction for 2024-2025 data

Extracts data for known top carriers directly without expensive aggregation queries.
Each carrier query is small and fast (2-5 minutes per carrier).
"""

import pandas as pd
import numpy as np
import pymssql
import json
import os
import warnings
from datetime import datetime

# Suppress pandas warning about pymssql (it works fine, pandas just prefers SQLAlchemy)
warnings.filterwarnings('ignore', message='.*SQLAlchemy.*')

# Database connection
DB_CONFIG = {
    'server': 'USAWSSTGWALDB20.awsnonprod.local',
    'database': 'blink_copy',
    'user': 'ai_ml',
    'password': 'Eyefinity@2025'
}

# Known top carriers (from previous analysis)
TOP_CARRIERS = [
    'VSP',
    'EYEMED',
    'DAVIS VISION',
    'SPECTERA - VISION ONLY',
    'ENVOLVE BENEFIT OPTIONS',
    'VSP MEDICAID',
    'SUPERIOR VISION SERVICES',
    'MARCH VISION CARE',
    'NVA',
    'SPECTERA (OPTUMHEALTH VISION)',
    'ICARE HEALTH SOLUTIONS',
    'AVESIS',
    'EYE QUEST',
    'ANTHEM BLUE CROSS',
    'UNITED HEALTHCARE',
    'AETNA',
    'CIGNA',
    'HUMANA',
    'BLUE CROSS BLUE SHIELD'
]


def create_connection():
    """Create database connection"""
    conn = pymssql.connect(
        server=DB_CONFIG['server'],
        user=DB_CONFIG['user'],
        password=DB_CONFIG['password'],
        database=DB_CONFIG['database']
    )
    return conn


def extract_carrier_data(conn, carrier_name, start_date='2024-01-01', limit=500000):
    """Extract 2024-2025 data for a specific carrier - TWO-QUERY APPROACH"""

    print(f"\n📥 Extracting: {carrier_name}")
    print(f"   Date: {start_date} to present")
    print(f"   Limit: {limit:,} items")

    import time
    
    # QUERY 1: Get base claim data (FAST - no BillingTransaction join!)
    limit_clause = f"TOP {limit}" if limit else ""

    query1 = f"""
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

    print(f"   🔍 Query 1: Extracting base claim data...", flush=True)
    start_time = time.time()
    df = pd.read_sql(query1, conn)
    elapsed1 = time.time() - start_time
    print(f"   ✅ Query 1: {len(df):,} items from {df['ClaimId'].nunique():,} claims ({elapsed1:.1f}s)", flush=True)

    if len(df) == 0:
        return df
    
    # QUERY 2: Get payment data for those specific LineItemIds
    line_item_ids = df['LineItemId'].unique().tolist()
    
    # Split into chunks to avoid SQL parameter limits
    chunk_size = 1000
    payment_dfs = []
    
    print(f"   🔍 Query 2: Getting payments for {len(line_item_ids):,} line items...", flush=True)
    start_time = time.time()
    
    for i in range(0, len(line_item_ids), chunk_size):
        chunk = line_item_ids[i:i+chunk_size]
        ids_str = ','.join(map(str, chunk))
        
        query2 = f"""
        SELECT 
            LineItemId,
            SUM(CASE WHEN TransTypeId = 1 THEN Amount ELSE 0 END) AS InsurancePayment,
            SUM(CASE WHEN TransTypeId = 2 THEN Amount ELSE 0 END) AS PatientPayment
        FROM BillingTransaction WITH (NOLOCK)
        WHERE LineItemId IN ({ids_str})
        GROUP BY LineItemId
        """
        
        chunk_df = pd.read_sql(query2, conn)
        payment_dfs.append(chunk_df)
    
    # Combine all payment chunks
    if payment_dfs:
        payments = pd.concat(payment_dfs, ignore_index=True)
        elapsed2 = time.time() - start_time
        print(f"   ✅ Query 2: {len(payments):,} line items with payment data ({elapsed2:.1f}s)", flush=True)
        
        # Merge payments into main dataframe
        df = df.merge(payments, on='LineItemId', how='left')
        
        # Fill NaN with 0 for line items without transactions
        df['InsurancePayment'] = df['InsurancePayment'].fillna(0)
        df['PatientPayment'] = df['PatientPayment'].fillna(0)
    else:
        # No payments found - add empty columns
        df['InsurancePayment'] = 0
        df['PatientPayment'] = 0
    
    total_time = elapsed1 + (time.time() - start_time)
    print(f"   ✅ Total extraction time: {total_time:.1f}s", flush=True)

    return df


def engineer_features(df):
    """Add computed features"""

    # Item type mapping
    item_type_map = {
        1: 'Frame', 8: 'LensGroup', 9: 'LensBase', 10: 'MaterialAddon',
        11: 'StyleAddon', 12: 'ColorCoatAddon', 15: 'Coating',
        16: 'ExtrasTreatments', 2: 'Exam', 3: 'ContactLens'
    }
    df['ItemTypeName'] = df['ItemTypeId'].map(item_type_map).fillna('Other')

    # Target variables - ACTUAL PAYMENTS (not calculated!)
    # InsurancePayment and PatientPayment are now from BillingTransaction
    # These are the TRUE amounts that were paid, which is what we want to predict!
    
    # Also keep billed amount for reference
    df['PatientResponsibility'] = df['BilledAmount']
    
    # Total amount paid
    df['TotalPaid'] = df['InsurancePayment'] + df['PatientPayment']

    # Timing features
    df['ServiceYear'] = pd.to_datetime(df['ServiceDate']).dt.year
    df['ServiceMonth'] = pd.to_datetime(df['ServiceDate']).dt.month
    df['ServiceDayOfWeek'] = pd.to_datetime(df['ServiceDate']).dt.dayofweek + 1

    # Coverage rates - now based on ACTUAL payments
    df['ActualInsuranceCoverageRate'] = np.where(df['RetailPrice'] > 0, df['InsurancePayment'] / df['RetailPrice'], 0)
    df['ActualPatientPayRate'] = np.where(df['RetailPrice'] > 0, df['PatientPayment'] / df['RetailPrice'], 0)
    
    # Expected vs Actual - useful for model training
    df['ExpectedInsurancePay'] = np.where(df['AllowedAmount'] > df['CopayAmount'], 
                                          df['AllowedAmount'] - df['CopayAmount'], 0)
    df['PaymentDifference'] = df['InsurancePayment'] - df['ExpectedInsurancePay']

    # Complexity
    df['NumLineItems'] = df.groupby('ClaimId')['LineItemId'].transform('count')
    df['NumItemsInOrder'] = df.groupby('OrderNum')['InvoiceDetailId'].transform('count')

    # Clean up
    df['CompanyId'] = df['CompanyID'].astype(str).fillna('Unknown')
    df['OfficeNum'] = df['OfficeNum'].fillna('Unknown')

    return df


def clean_data(df):
    """Clean and validate"""
    initial = len(df)

    df = df[df['RetailPrice'] > 0]
    df = df[df['InsurancePayment'] >= 0]  # Use actual payment instead of calculated benefit
    df = df[df['PatientPayment'] >= 0]     # Validate patient payment

    removed = initial - len(df)
    if removed > 0:
        print(f"   ⚠️  Removed {removed:,} invalid records ({removed / initial * 100:.1f}%)")

    return df


def save_carrier_data(df, carrier_name, output_dir):
    """Save carrier dataset"""

    safe_name = carrier_name.replace(' ', '_').replace('-', '_').replace('/', '_')
    safe_name = ''.join(c for c in safe_name if c.isalnum() or c == '_')

    timestamp = datetime.now().strftime('%Y%m%d')
    filename = f"{safe_name}_{timestamp}.csv"
    filepath = os.path.join(output_dir, filename)

    df.to_csv(filepath, index=False)
    size_mb = os.path.getsize(filepath) / (1024 * 1024)

    print(f"   💾 Saved: {filename} ({size_mb:.1f} MB)")

    # Summary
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
        'avg_payments': {
            'avg_insurance_payment': float(df['InsurancePayment'].mean()),
            'avg_patient_payment': float(df['PatientPayment'].mean()),
            'avg_retail': float(df['RetailPrice'].mean()),
            'avg_allowed': float(df['AllowedAmount'].mean())
        },
        'avg_coverage': {
            'actual_insurance_rate': float(df['ActualInsuranceCoverageRate'].mean()),
            'actual_patient_rate': float(df['ActualPatientPayRate'].mean())
        },
        'file_size_mb': size_mb
    }

    summary_file = filepath.replace('.csv', '_summary.json')
    with open(summary_file, 'w') as f:
        json.dump(summary, f, indent=2)

    return summary


def main():
    print("=" * 70, flush=True)
    print("FAST CARRIER-SPECIFIC EXTRACTION - 2024-2025 DATA", flush=True)
    print("=" * 70, flush=True)

    OUTPUT_DIR = "ml_data_by_carrier"
    START_DATE = '2024-01-01'
    LIMIT_PER_CARRIER = 500000  # 500K items per carrier

    os.makedirs(OUTPUT_DIR, exist_ok=True)

    print(f"\n📊 Will extract data for {len(TOP_CARRIERS)} carriers", flush=True)
    print(f"📅 Date range: {START_DATE} to present", flush=True)
    print(f"🎯 Limit per carrier: {LIMIT_PER_CARRIER:,} items", flush=True)
    print(f"{'=' * 70}\n", flush=True)

    conn = create_connection()
    print("✅ Connected to database\n", flush=True)

    results = []

    for idx, carrier in enumerate(TOP_CARRIERS, 1):
        print(f"[{idx}/{len(TOP_CARRIERS)}] {carrier}", flush=True)

        try:
            # Extract
            df = extract_carrier_data(conn, carrier, start_date=START_DATE, limit=LIMIT_PER_CARRIER)

            if len(df) < 100:
                print(f"   ⚠️  Skipping - insufficient data ({len(df)} items)\n")
                continue

            # Engineer
            print(f"   🔧 Engineering features...", flush=True)
            df = engineer_features(df)

            # Clean
            df = clean_data(df)

            if len(df) < 50:
                print(f"   ⚠️  Skipping - too few after cleaning ({len(df)} items)\n", flush=True)
                continue

            # Save
            summary = save_carrier_data(df, carrier, OUTPUT_DIR)
            results.append(summary)

            print(f"   ✅ Complete\n", flush=True)

        except Exception as e:
            print(f"   ❌ Error: {e}\n", flush=True)
            continue

    conn.close()

    # Final summary
    print("=" * 70)
    print("EXTRACTION COMPLETE")
    print("=" * 70)
    print(f"✅ Successfully extracted {len(results)} carriers")
    print(f"✅ Total items: {sum(r['total_items'] for r in results):,}")
    print(f"✅ Total claims: {sum(r['unique_claims'] for r in results):,}")
    print(f"✅ Files saved to: {OUTPUT_DIR}/")

    # Save manifest
    manifest = {
        'extraction_date': datetime.now().isoformat(),
        'date_range': {'start': START_DATE, 'end': 'present'},
        'carriers_extracted': len(results),
        'total_items': sum(r['total_items'] for r in results),
        'total_claims': sum(r['unique_claims'] for r in results),
        'carriers': results
    }

    manifest_file = os.path.join(OUTPUT_DIR, 'extraction_manifest_2024_2025.json')
    with open(manifest_file, 'w') as f:
        json.dump(manifest, f, indent=2)

    print(f"\n📊 Top Carriers by Volume:")
    for r in sorted(results, key=lambda x: x['total_items'], reverse=True)[:10]:
        print(f"   {r['carrier_name']:<35} {r['total_items']:>10,} items, {r['unique_claims']:>8,} claims")

    print(f"\n✨ Next: Train carrier-specific models")
    print(f"   cd ../MLModelTraining")
    print(f"   python3 train_by_carrier.py")


if __name__ == "__main__":
    main()
