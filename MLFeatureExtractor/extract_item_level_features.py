"""
Item-Level Claims Payment Prediction - Feature Extraction
==========================================================

This script extracts ITEM-LEVEL features (Frame, Lens, Coatings, etc.)
for predicting insurance benefits and patient responsibility per item type.

This enables predictions like:
- Frame: $249.95 retail → $193.99 insurance → $55.96 patient
- Coating: $145.00 retail → $65.00 insurance → $80.00 patient
"""

import pandas as pd
import numpy as np
from datetime import datetime
import pymssql
import json
import os

# Database connection parameters
DB_CONFIG = {
    'server': 'USAWSSTGWALDB20.awsnonprod.local',
    'database': 'blink_copy',
    'user': 'ai_ml',
    'password': 'Eyefinity@2025'
}

def create_connection():
    """Create database connection using pymssql"""
    try:
        conn = pymssql.connect(
            server=DB_CONFIG['server'],
            user=DB_CONFIG['user'],
            password=DB_CONFIG['password'],
            database=DB_CONFIG['database']
        )
        
        print("✅ Connected to database successfully!")
        return conn
    except Exception as e:
        print(f"❌ Error connecting to database: {e}")
        raise

def extract_item_level_features(conn, limit=None, start_date='2024-01-01'):
    """
    Extract ITEM-LEVEL features for ML training
    
    Each row = one item type per claim (Frame, Lens, Coating, etc.)
    
    Returns DataFrame with columns:
    - ItemTypeId, ItemTypeName
    - RetailPrice, InsuranceBenefit, PatientResponsibility
    - Carrier, Plan, Procedure Code
    - Patient demographics, timing features
    """
    
    print(f"\n📊 Extracting ITEM-LEVEL features from claims (start date: {start_date})...")
    
    limit_clause = f"TOP {limit}" if limit else ""
    
    # Simplified query - compute expensive fields in pandas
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
        AND bcd.CarrierName IS NOT NULL
        AND li.CurrentState = 'Fully Paid'
        AND bld.ProcedureCode IS NOT NULL
        AND invd.ItemType IS NOT NULL
        AND iid.Retail > 0
        
    ORDER BY bc.ServiceDate DESC
    """
    
    print("🔄 Executing query (this may take 5-15 minutes for large datasets)...")
    print(f"   Query parameters: limit={limit if limit else 'UNLIMITED'}, start_date={start_date}")
    import time
    start_time = time.time()
    
    df = pd.read_sql(query, conn)
    
    elapsed = time.time() - start_time
    print(f"✅ Query completed in {elapsed/60:.1f} minutes")
    print(f"✅ Extracted {len(df):,} items from {df['ClaimId'].nunique():,} claims")
    
    return df

def engineer_item_features(df):
    """
    Create additional engineered features for item-level predictions
    """
    
    print("\n🔧 Engineering item-level features...")
    
    # Add ItemTypeName
    item_type_map = {
        1: 'Frame',
        8: 'LensGroup',
        9: 'LensBase',
        10: 'MaterialAddon',
        11: 'StyleAddon',
        12: 'ColorCoatAddon',
        15: 'Coating',
        16: 'ExtrasTreatments',
        2: 'Exam',
        3: 'ContactLens'
    }
    df['ItemTypeName'] = df['ItemTypeId'].map(item_type_map).fillna('Other')
    
    # Calculate insurance/patient split
    df['EstimatedInsuranceBenefit'] = np.where(
        df['RetailPrice'] > 0,
        df['RetailPrice'] - df['BilledAmount'],
        0
    )
    df['EstimatedPatientResponsibility'] = df['BilledAmount']
    
    # Rename for model training
    df['InsuranceBenefit'] = df['EstimatedInsuranceBenefit']
    df['PatientResponsibility'] = df['EstimatedPatientResponsibility']
    
    # Add timing features
    df['ServiceYear'] = pd.to_datetime(df['ServiceDate']).dt.year
    df['ServiceMonth'] = pd.to_datetime(df['ServiceDate']).dt.month
    df['ServiceDayOfWeek'] = pd.to_datetime(df['ServiceDate']).dt.dayofweek + 1
    
    # Calculate patient age
    df['PatientAge'] = (
        pd.to_datetime(df['ServiceDate']).dt.year - 
        pd.to_datetime(df['PatientDob']).dt.year
    )
    
    # Add CompanyId as string
    df['CompanyId'] = df['CompanyID'].astype(str).fillna('Unknown')
    
    # Count claims complexity (calculate after data loaded)
    num_line_items = df.groupby('ClaimId')['LineItemId'].transform('count')
    df['NumLineItems'] = num_line_items
    
    num_items_in_order = df.groupby('OrderNum')['InvoiceDetailId'].transform('count')
    df['NumItemsInOrder'] = num_items_in_order
    
    # Benefit Coverage Rate (how much insurance covers)
    df['BenefitCoverageRate'] = np.where(
        df['RetailPrice'] > 0,
        df['InsuranceBenefit'] / df['RetailPrice'],
        0
    )
    
    # Patient Responsibility Rate
    df['PatientRespRate'] = np.where(
        df['RetailPrice'] > 0,
        df['PatientResponsibility'] / df['RetailPrice'],
        0
    )
    
    # Copay Percentage
    df['CopayPct'] = np.where(
        df['RetailPrice'] > 0,
        (df['CopayAmount'] / df['RetailPrice']) * 100,
        0
    )
    
    # Allowance vs Retail ratio
    df['AllowanceRatio'] = np.where(
        df['RetailPrice'] > 0,
        df['AllowedAmount'] / df['RetailPrice'],
        1.0
    )
    
    # Combine modifiers
    df['AllModifiers'] = (
        df['Modifier1'].fillna('') + '|' +
        df['Modifier2'].fillna('') + '|' +
        df['Modifier3'].fillna('') + '|' +
        df['Modifier4'].fillna('')
    ).str.strip('|')
    df['HasModifiers'] = (df['AllModifiers'].str.len() > 0).astype(int)
    df['NumModifiers'] = df['AllModifiers'].apply(lambda x: len([m for m in x.split('|') if m]))
    
    # Age groups
    df['AgeGroup'] = pd.cut(
        df['PatientAge'], 
        bins=[0, 18, 35, 50, 65, 120],
        labels=['0-18', '19-35', '36-50', '51-65', '65+']
    )
    
    # Timing features
    df['IsWeekend'] = df['ServiceDayOfWeek'].isin([1, 7]).astype(int)
    df['IsQ4'] = df['ServiceMonth'].isin([10, 11, 12]).astype(int)
    
    # Item category groups
    df['IsLensRelated'] = df['ItemTypeName'].isin(['LensBase', 'MaterialAddon', 'StyleAddon']).astype(int)
    df['IsCoatingRelated'] = df['ItemTypeName'].isin(['ColorCoatAddon', 'Coating', 'ExtrasTreatments']).astype(int)
    
    print(f"✅ Engineered {df.shape[1]} total features")
    
    return df

def calculate_item_type_stats(df):
    """
    Calculate historical statistics by Carrier/Plan/ItemType
    This helps the model learn carrier-specific coverage patterns
    """
    
    print("\n📈 Calculating Carrier/Plan/ItemType statistics...")
    
    # Group by carrier, plan, and item type
    stats = df.groupby(['CarrierName', 'PlanName', 'ItemTypeName']).agg({
        'BenefitCoverageRate': ['mean', 'std', 'count'],
        'PatientRespRate': ['mean', 'std'],
        'InsuranceBenefit': ['mean', 'median', 'std'],
        'PatientResponsibility': ['mean', 'median', 'std'],
        'RetailPrice': ['mean', 'median']
    }).reset_index()
    
    # Flatten column names
    stats.columns = [
        'CarrierName', 'PlanName', 'ItemTypeName',
        'AvgBenefitCoverageRate', 'StdBenefitCoverageRate', 'ClaimCount',
        'AvgPatientRespRate', 'StdPatientRespRate',
        'AvgInsuranceBenefit', 'MedianInsuranceBenefit', 'StdInsuranceBenefit',
        'AvgPatientResp', 'MedianPatientResp', 'StdPatientResp',
        'AvgRetailPrice', 'MedianRetailPrice'
    ]
    
    # Merge back to main dataframe
    df = df.merge(
        stats,
        on=['CarrierName', 'PlanName', 'ItemTypeName'],
        how='left'
    )
    
    print(f"✅ Added {len(stats):,} carrier/plan/item-type combinations")
    
    return df, stats

def clean_item_data(df):
    """
    Clean and validate item-level data
    """
    
    print("\n🧹 Cleaning item-level data...")
    
    initial_rows = len(df)
    
    print(f"  Initial rows: {initial_rows}")
    print(f"  Retail > 0: {(df['RetailPrice'] > 0).sum()}")
    print(f"  Insurance >= 0: {(df['InsuranceBenefit'] >= 0).sum()}")
    print(f"  Patient >= 0: {(df['PatientResponsibility'] >= 0).sum()}")
    print(f"  Age 0-120: {df['PatientAge'].between(0, 120).sum()}")
    
    # Remove invalid records
    df = df[df['RetailPrice'] > 0]  # Must have retail price
    print(f"  After RetailPrice filter: {len(df)}")
    df = df[df['InsuranceBenefit'] >= 0]  # Non-negative benefits
    print(f"  After InsuranceBenefit filter: {len(df)}")
    df = df[df['PatientResponsibility'] >= 0]  # Non-negative patient resp
    print(f"  After PatientResp filter: {len(df)}")
    
    # Fix invalid ages (set to median if outside range)
    valid_age_mask = df['PatientAge'].between(0, 120)
    print(f"  Records with valid age: {valid_age_mask.sum()} / {len(df)}")
    if valid_age_mask.sum() == 0:
        print("  WARNING: All ages invalid, setting to default age 40")
        df['PatientAge'] = 40
    else:
        median_age = df.loc[valid_age_mask, 'PatientAge'].median()
        df.loc[~valid_age_mask, 'PatientAge'] = median_age
        print(f"  Fixed {(~valid_age_mask).sum()} invalid ages to median: {median_age}")
    
    # Remove extreme outliers (>99.5th percentile)
    retail_max = df['RetailPrice'].quantile(0.995)
    df = df[df['RetailPrice'] <= retail_max]
    
    # Handle missing values
    df['OfficeNum'] = df['OfficeNum'].fillna('Unknown')
    df['CompanyId'] = df['CompanyId'].fillna('Unknown')
    df['PatientSex'] = df['PatientSex'].fillna('U')
    df['ItemID'] = df['ItemID'].fillna('0')
    
    # Cap coverage rates to reasonable ranges
    df['BenefitCoverageRate'] = df['BenefitCoverageRate'].clip(0, 1.5)
    df['PatientRespRate'] = df['PatientRespRate'].clip(0, 1.0)
    
    removed_rows = initial_rows - len(df)
    if removed_rows > 0:
        print(f"⚠️  Removed {removed_rows:,} invalid records ({removed_rows/initial_rows*100:.1f}%)")
    
    print(f"✅ Clean dataset: {len(df):,} items")
    
    return df

def generate_data_summary(df, stats, output_path):
    """Generate comprehensive data summary"""
    
    print("\n📖 Generating data summary...")
    
    summary = {
        'metadata': {
            'generated_date': datetime.now().isoformat(),
            'num_items': len(df),
            'num_claims': df['ClaimId'].nunique(),
            'num_carriers': df['CarrierName'].nunique(),
            'num_plans': df.groupby(['CarrierName', 'PlanName']).ngroups,
            'date_range': {
                'start': df['ServiceDate'].min().isoformat() if not df.empty else None,
                'end': df['ServiceDate'].max().isoformat() if not df.empty else None
            }
        },
        'item_types': {
            'distribution': df['ItemTypeName'].value_counts().to_dict(),
            'avg_retail_by_type': df.groupby('ItemTypeName')['RetailPrice'].mean().to_dict(),
            'avg_insurance_by_type': df.groupby('ItemTypeName')['InsuranceBenefit'].mean().to_dict(),
            'avg_patient_by_type': df.groupby('ItemTypeName')['PatientResponsibility'].mean().to_dict()
        },
        'coverage_patterns': {
            'avg_benefit_coverage_rate': float(df['BenefitCoverageRate'].mean()),
            'avg_patient_resp_rate': float(df['PatientRespRate'].mean()),
            'frames_avg_coverage': float(df[df['ItemTypeName'] == 'Frame']['BenefitCoverageRate'].mean()) if 'Frame' in df['ItemTypeName'].values else 0,
            'lenses_avg_coverage': float(df[df['ItemTypeName'] == 'LensBase']['BenefitCoverageRate'].mean()) if 'LensBase' in df['ItemTypeName'].values else 0,
            'coatings_avg_coverage': float(df[df['ItemTypeName'] == 'Coating']['BenefitCoverageRate'].mean()) if 'Coating' in df['ItemTypeName'].values else 0
        },
        'top_carriers': df['CarrierName'].value_counts().head(10).to_dict(),
        'feature_groups': {
            'identifiers': ['ClaimId', 'LineItemId', 'InvoiceDetailId'],
            'item_info': ['ItemTypeId', 'ItemTypeName', 'ItemID', 'ItemDescription'],
            'pricing': ['RetailPrice', 'AllowedAmount', 'CopayAmount', 'Quantity'],
            'targets': ['InsuranceBenefit', 'PatientResponsibility', 'BilledAmount'],
            'carrier_plan': ['CarrierName', 'PlanName', 'CarrierId', 'PlanId'],
            'procedure': ['ProcedureCode', 'Modifier1', 'Modifier2', 'Modifier3', 'Modifier4'],
            'demographics': ['PatientAge', 'PatientSex', 'AgeGroup'],
            'timing': ['ServiceDate', 'ServiceYear', 'ServiceMonth', 'ServiceDayOfWeek'],
            'engineered': ['BenefitCoverageRate', 'PatientRespRate', 'CopayPct', 'AllowanceRatio']
        }
    }
    
    summary_path = output_path.replace('.csv', '_summary.json')
    with open(summary_path, 'w') as f:
        json.dump(summary, f, indent=2, default=str)
    
    print(f"✅ Data summary saved: {summary_path}")
    
    return summary

def main():
    """Main execution function"""
    
    print("=" * 70)
    print("Item-Level Claims Payment Prediction - Feature Extraction")
    print("=" * 70)
    
    # Configuration
    OUTPUT_DIR = "ml_data_item_level"
    LIMIT = None  # No limit - extract ALL available data for maximum training
    START_DATE = '2020-01-01'  # 5 years of historical data
    
    # Create output directory
    os.makedirs(OUTPUT_DIR, exist_ok=True)
    
    try:
        # Connect to database
        conn = create_connection()
        
        # Extract item-level features
        df = extract_item_level_features(conn, limit=LIMIT, start_date=START_DATE)
        
        # Engineer features
        df = engineer_item_features(df)
        
        # Calculate statistics
        df, stats = calculate_item_type_stats(df)
        
        # Clean data
        df = clean_item_data(df)
        
        # Save to CSV
        timestamp = datetime.now().strftime('%Y%m%d_%H%M%S')
        
        # Main features file
        features_path = f"{OUTPUT_DIR}/item_level_features_{timestamp}.csv"
        df.to_csv(features_path, index=False)
        print(f"\n💾 Item-level features saved: {features_path}")
        print(f"   Shape: {df.shape[0]:,} rows × {df.shape[1]} columns")
        
        # Statistics file
        stats_path = f"{OUTPUT_DIR}/item_type_stats_{timestamp}.csv"
        stats.to_csv(stats_path, index=False)
        print(f"💾 Item-type statistics saved: {stats_path}")
        
        # Generate summary
        summary = generate_data_summary(df, stats, features_path)
        
        # Print summary statistics
        print("\n📊 Summary Statistics:")
        print(f"   Date range: {df['ServiceDate'].min()} to {df['ServiceDate'].max()}")
        print(f"   Unique claims: {df['ClaimId'].nunique():,}")
        print(f"   Unique carriers: {df['CarrierName'].nunique():,}")
        print(f"   Unique plans: {df.groupby(['CarrierName', 'PlanName']).ngroups:,}")
        
        print("\n📦 Item Type Distribution:")
        item_counts = df['ItemTypeName'].value_counts()
        for item_type, count in item_counts.items():
            print(f"   {item_type}: {count:,} items")
        
        print("\n💰 Average Coverage by Item Type:")
        for item_type in df['ItemTypeName'].unique():
            subset = df[df['ItemTypeName'] == item_type]
            avg_coverage = subset['BenefitCoverageRate'].mean()
            avg_retail = subset['RetailPrice'].mean()
            avg_insurance = subset['InsuranceBenefit'].mean()
            avg_patient = subset['PatientResponsibility'].mean()
            print(f"   {item_type}:")
            print(f"      Avg Retail: ${avg_retail:.2f}")
            print(f"      Avg Insurance: ${avg_insurance:.2f} ({avg_coverage:.1%} coverage)")
            print(f"      Avg Patient: ${avg_patient:.2f}")
        
        print("\n✅ Item-level feature extraction complete!")
        print(f"\n📁 Output files:")
        print(f"   - {features_path}")
        print(f"   - {stats_path}")
        print(f"   - {features_path.replace('.csv', '_summary.json')}")
        
        conn.close()
        
    except Exception as e:
        print(f"\n❌ Error during extraction: {e}")
        import traceback
        traceback.print_exc()
        raise

if __name__ == "__main__":
    main()
