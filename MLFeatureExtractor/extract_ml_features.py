"""
Claims Payment Prediction - Feature Extraction Script
=====================================================

This script extracts features from fully-paid claims for machine learning model training.

Target Variables:
- Actual payment amount
- Payment rate (paid/billed)
- Adjustment flag
- Write-off flag

Features:
- Carrier & Plan information
- Procedure codes & modifiers
- Product details (item type, pricing)
- Patient demographics
- Office/Company
- Claim characteristics

Output: CSV file ready for ML training
"""

import pandas as pd
from datetime import datetime
import numpy as np
import json
from sqlalchemy import create_engine
from urllib.parse import quote_plus

# Database connection parameters
DB_CONFIG = {
    'server': 'USAWSSTGWALDB20.awsnonprod.local',
    'port': 1433,
    'database': 'blink_copy',
    'user': 'ai_ml',
    'password': 'Eyefinity@2025'
}

def create_connection():
    """Create database connection using SQLAlchemy"""
    try:
        # Build connection string for SQLAlchemy
        connection_string = (
            f"mssql+pymssql://{DB_CONFIG['user']}:{quote_plus(DB_CONFIG['password'])}"
            f"@{DB_CONFIG['server']}:{DB_CONFIG['port']}/{DB_CONFIG['database']}"
        )
        
        engine = create_engine(
            connection_string,
            pool_pre_ping=True,  # Verify connections before using
            pool_recycle=3600,   # Recycle connections after 1 hour
            echo=False           # Set to True for SQL debugging
        )
        
        # Test connection
        with engine.connect() as conn:
            pass
        
        print("✅ Connected to database successfully!")
        return engine
    except Exception as e:
        print(f"❌ Error connecting to database: {e}")
        raise

def extract_ml_features(conn, limit=None, start_date='2024-01-01'):
    """
    Extract features for ML training from fully-paid claims
    
    Parameters:
    - conn: Database connection
    - limit: Optional limit on number of claims (for testing)
    - start_date: Start date for claim extraction
    
    Returns:
    - DataFrame with features
    """
    
    print(f"\n📊 Extracting ML features from claims (start date: {start_date})...")
    
    # Build SQL query
    limit_clause = f"TOP {limit}" if limit else ""
    
    query = f"""
    SELECT {limit_clause}
        -- Identifiers
        bc.ClaimId,
        li.LineItemId,
        
        -- Target Variables (what we want to predict)
        ISNULL(SUM(CASE WHEN bt.TransTypeId = 1 THEN bt.Amount ELSE 0 END), 0) AS InsurancePayment,
        ISNULL(SUM(CASE WHEN bt.TransTypeId = 2 THEN bt.Amount ELSE 0 END), 0) AS PatientPayment,
        ISNULL(SUM(CASE WHEN bt.TransTypeId NOT IN (1,2) THEN bt.Amount ELSE 0 END), 0) AS TotalAdjustments,
        (ISNULL(SUM(CASE WHEN bt.TransTypeId IN (1,2) THEN bt.Amount ELSE 0 END), 0)) AS TotalPaid,
        ISNULL(ar.InsAR, 0) + ISNULL(ar.PatAR, 0) AS OutstandingBalance,
        CASE WHEN ISNULL(SUM(CASE WHEN bt.TransTypeId NOT IN (1,2) THEN 1 ELSE 0 END), 0) > 0 THEN 1 ELSE 0 END AS HasAdjustment,
        CASE WHEN ISNULL(ar.InsAR, 0) + ISNULL(ar.PatAR, 0) > 0 THEN 1 ELSE 0 END AS HasOutstanding,
        
        -- Billing Information
        ISNULL(iid.Retail, 0) AS Retail,
        ISNULL(iid.Allowance, 0) AS Allowed,
        ISNULL(iid.Copay, 0) AS Copay,
        ISNULL(iid.Receivable, 0) AS BilledAmount,
        ISNULL(iid.Quantity, 1) AS Quantity,
        
        -- Procedure & Modifiers
        bld.ProcedureCode,
        ISNULL(iid.Modifier1, '') AS Modifier1,
        ISNULL(iid.Modifier2, '') AS Modifier2,
        ISNULL(iid.Modifier3, '') AS Modifier3,
        ISNULL(iid.Modifier4, '') AS Modifier4,
        
        -- Product Information
        ISNULL(CAST(invd.ItemType AS VARCHAR), '') AS ItemType,
        ISNULL(li.ItemDescription, '') AS ItemDescription,
        
        -- Carrier & Plan
        bcd.CarrierName,
        bcd.PlanName,
        bcd.CarrierId,
        bcd.PlanId,
        
        -- Location
        bcd.OfficeNum,
        CAST('' AS VARCHAR(50)) AS CompanyId,  -- CompanyId not in BillingClaimData
        
        -- Patient Demographics
        bcd.PatientSex,
        DATEDIFF(YEAR, bcd.PatientDob, bc.ServiceDate) AS PatientAge,
        
        -- Claim Characteristics
        bc.ServiceDate,
        DATEPART(WEEKDAY, bc.ServiceDate) AS ServiceDayOfWeek,
        DATEPART(MONTH, bc.ServiceDate) AS ServiceMonth,
        li.CurrentState AS LineItemStatus,
        
        -- Timing
        MIN(bt.TransactionDate) AS FirstPaymentDate,
        DATEDIFF(DAY, bc.ServiceDate, MIN(bt.TransactionDate)) AS DaysToFirstPayment,
        
        -- Claim Complexity
        (SELECT COUNT(*) FROM BillingClaimLineItem WHERE ClaimId = bc.ClaimId) AS NumLineItems,
        (SELECT COUNT(*) FROM BillingLineDetails WHERE LineItemId = li.LineItemId) AS NumRevisions
        
    FROM BillingClaim bc WITH (NOLOCK)
    INNER JOIN BillingClaimData bcd WITH (NOLOCK) ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
    INNER JOIN BillingClaimLineItem li WITH (NOLOCK) ON li.ClaimId = bc.ClaimId
    INNER JOIN BillingLineDetails bld WITH (NOLOCK) ON bld.LineItemId = li.LineItemId AND bld.IsCurrent = 1
    LEFT JOIN BillingTransaction bt WITH (NOLOCK) ON bt.LineItemId = li.LineItemId
    LEFT JOIN BillingLineItemCurrentAR ar WITH (NOLOCK) ON ar.LineItemId = li.LineItemId
    LEFT JOIN InvoiceDet invd WITH (NOLOCK) ON invd.OrderNum = li.OrderNum AND invd.LineNum = li.InvoiceDetailLineNum
    LEFT JOIN InvoiceInsuranceDet iid WITH (NOLOCK) ON iid.InvoiceDetailID = invd.ID
    
    WHERE bc.ServiceDate >= '{start_date}'
        AND bc.ServiceDate < GETDATE()
        AND bcd.CarrierName IS NOT NULL
        AND bld.ProcedureCode IS NOT NULL
    
    GROUP BY 
        bc.ClaimId, li.LineItemId, bc.ServiceDate,
        bcd.CarrierName, bcd.PlanName, bcd.CarrierId, bcd.PlanId,
        bcd.OfficeNum,
        bcd.PatientSex, bcd.PatientDob,
        bld.ProcedureCode,
        invd.ItemType, li.ItemDescription, li.CurrentState,
        iid.Retail, iid.Allowance, iid.Copay, iid.Receivable, iid.Quantity,
        iid.Modifier1, iid.Modifier2, iid.Modifier3, iid.Modifier4,
        ar.InsAR, ar.PatAR
    
    HAVING ISNULL(SUM(CASE WHEN bt.TransTypeId IN (1,2) THEN bt.Amount ELSE 0 END), 0) > 0
    
    ORDER BY bc.ServiceDate DESC
    """
    
    print("🔄 Executing query (this may take a few minutes)...")
    df = pd.read_sql(query, conn)
    
    print(f"✅ Extracted {len(df):,} line items from {df['ClaimId'].nunique():,} claims")
    
    return df

def engineer_features(df):
    """
    Create additional engineered features
    
    Parameters:
    - df: DataFrame with raw features
    
    Returns:
    - DataFrame with additional engineered features
    """
    
    print("\n🔧 Engineering additional features...")
    
    # Payment rate (key target variable)
    df['PaymentRate'] = np.where(
        df['BilledAmount'] > 0,
        df['TotalPaid'] / df['BilledAmount'],
        0
    )
    
    # Variance from billed
    df['PaymentVariance'] = df['TotalPaid'] - df['BilledAmount']
    df['PaymentVariancePct'] = np.where(
        df['BilledAmount'] > 0,
        (df['PaymentVariance'] / df['BilledAmount']) * 100,
        0
    )
    
    # Adjustment rate
    df['AdjustmentRate'] = np.where(
        df['BilledAmount'] > 0,
        df['TotalAdjustments'] / df['BilledAmount'],
        0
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
    
    # Pricing relationships
    df['RetailToAllowed'] = np.where(
        df['Allowed'] > 0,
        df['Retail'] / df['Allowed'],
        1.0
    )
    df['CopayPct'] = np.where(
        df['Retail'] > 0,
        (df['Copay'] / df['Retail']) * 100,
        0
    )
    
    # Day of week categories
    df['IsWeekend'] = df['ServiceDayOfWeek'].isin([1, 7]).astype(int)  # Sunday=1, Saturday=7
    
    # Age groups
    df['AgeGroup'] = pd.cut(
        df['PatientAge'], 
        bins=[0, 18, 35, 50, 65, 120],
        labels=['0-18', '19-35', '36-50', '51-65', '65+']
    )
    
    # Payment outcome categories
    df['PaymentOutcome'] = pd.cut(
        df['PaymentRate'],
        bins=[-np.inf, 0.01, 0.5, 0.9, 1.01, np.inf],
        labels=['Denied', 'Partial', 'MostlyPaid', 'FullyPaid', 'Overpaid']
    )
    
    print(f"✅ Engineered {df.shape[1]} total features")
    
    return df

def add_carrier_plan_stats(df):
    """
    Add historical statistics by carrier/plan
    
    Parameters:
    - df: DataFrame with features
    
    Returns:
    - DataFrame with carrier/plan aggregates
    """
    
    print("\n📈 Calculating carrier/plan statistics...")
    
    # Group by carrier/plan
    carrier_plan_stats = df.groupby(['CarrierName', 'PlanName']).agg({
        'PaymentRate': ['mean', 'std', 'count'],
        'HasAdjustment': 'mean',
        'HasOutstanding': 'mean',
        'DaysToFirstPayment': 'mean'
    }).reset_index()
    
    # Flatten column names
    carrier_plan_stats.columns = [
        'CarrierName', 'PlanName',
        'AvgPaymentRate_CarrierPlan', 'StdPaymentRate_CarrierPlan', 'ClaimCount_CarrierPlan',
        'AdjustmentRate_CarrierPlan', 'OutstandingRate_CarrierPlan', 'AvgDaysToPayment_CarrierPlan'
    ]
    
    # Merge back
    df = df.merge(carrier_plan_stats, on=['CarrierName', 'PlanName'], how='left')
    
    # Add procedure stats
    procedure_stats = df.groupby('ProcedureCode').agg({
        'PaymentRate': ['mean', 'std', 'count'],
        'HasAdjustment': 'mean'
    }).reset_index()
    
    procedure_stats.columns = [
        'ProcedureCode',
        'AvgPaymentRate_Procedure', 'StdPaymentRate_Procedure', 'ClaimCount_Procedure',
        'AdjustmentRate_Procedure'
    ]
    
    df = df.merge(procedure_stats, on='ProcedureCode', how='left')
    
    print(f"✅ Added carrier/plan and procedure statistics")
    
    return df

def clean_data(df):
    """
    Clean and validate data
    
    Parameters:
    - df: DataFrame with features
    
    Returns:
    - Cleaned DataFrame
    """
    
    print("\n🧹 Cleaning data...")
    
    initial_rows = len(df)
    
    # Remove invalid records
    df = df[df['BilledAmount'] > 0]  # Must have valid billed amount
    df = df[df['TotalPaid'] >= 0]  # Paid amount should be non-negative
    df = df[df['PatientAge'].between(0, 120)]  # Valid age range
    
    # Handle missing values
    df['ItemType'] = df['ItemType'].fillna('Unknown')
    df['ItemDescription'] = df['ItemDescription'].fillna('Unknown')
    df['OfficeNum'] = df['OfficeNum'].fillna('Unknown')
    df['CompanyId'] = df['CompanyId'].fillna('Unknown')
    df['PatientSex'] = df['PatientSex'].fillna('U')
    
    # Cap extreme values
    df['PaymentRate'] = df['PaymentRate'].clip(0, 2.0)  # Max 200% payment
    df['DaysToFirstPayment'] = df['DaysToFirstPayment'].clip(0, 365)  # Max 1 year
    
    removed_rows = initial_rows - len(df)
    if removed_rows > 0:
        print(f"⚠️  Removed {removed_rows:,} invalid records ({removed_rows/initial_rows*100:.1f}%)")
    
    print(f"✅ Clean dataset: {len(df):,} records")
    
    return df

def generate_data_dictionary(df, output_path):
    """Generate data dictionary describing all features"""
    
    print("\n📖 Generating data dictionary...")
    
    dictionary = {
        'metadata': {
            'generated_date': datetime.now().isoformat(),
            'num_records': len(df),
            'num_features': df.shape[1],
            'num_claims': df['ClaimId'].nunique(),
            'date_range': {
                'start': df['ServiceDate'].min().isoformat() if not df.empty else None,
                'end': df['ServiceDate'].max().isoformat() if not df.empty else None
            }
        },
        'target_variables': {
            'TotalPaid': 'Total amount paid (insurance + patient)',
            'PaymentRate': 'Ratio of paid to billed (0-1+ range)',
            'HasAdjustment': 'Binary flag: 1 if adjustments exist',
            'HasOutstanding': 'Binary flag: 1 if balance remains',
            'PaymentOutcome': 'Categorical: Denied/Partial/MostlyPaid/FullyPaid/Overpaid'
        },
        'feature_groups': {
            'identifiers': ['ClaimId', 'LineItemId'],
            'pricing': ['Retail', 'Allowed', 'Copay', 'BilledAmount', 'Quantity'],
            'procedure': ['ProcedureCode', 'Modifier1', 'Modifier2', 'Modifier3', 'Modifier4', 'ItemType', 'ItemDescription'],
            'carrier_plan': ['CarrierName', 'PlanName', 'CarrierId', 'PlanId'],
            'location': ['OfficeNum', 'CompanyId'],
            'demographics': ['PatientAge', 'PatientSex', 'AgeGroup'],
            'timing': ['ServiceDate', 'ServiceDayOfWeek', 'ServiceMonth', 'DaysToFirstPayment'],
            'complexity': ['NumLineItems', 'NumRevisions', 'HasModifiers', 'NumModifiers'],
            'aggregates': ['AvgPaymentRate_CarrierPlan', 'AdjustmentRate_CarrierPlan', 'OutstandingRate_CarrierPlan']
        },
        'statistics': {
            'payment_rate': {
                'mean': float(df['PaymentRate'].mean()),
                'median': float(df['PaymentRate'].median()),
                'std': float(df['PaymentRate'].std())
            },
            'adjustment_rate': float(df['HasAdjustment'].mean()),
            'outstanding_rate': float(df['HasOutstanding'].mean()),
            'top_carriers': df['CarrierName'].value_counts().head(10).to_dict(),
            'top_procedures': df['ProcedureCode'].value_counts().head(10).to_dict()
        }
    }
    
    dict_path = output_path.replace('.csv', '_dictionary.json')
    with open(dict_path, 'w') as f:
        json.dump(dictionary, f, indent=2, default=str)
    
    print(f"✅ Data dictionary saved: {dict_path}")

def main():
    """Main execution function"""
    
    print("=" * 70)
    print("Claims Payment Prediction - Feature Extraction")
    print("=" * 70)
    
    # Configuration
    OUTPUT_DIR = "ml_data"
    LIMIT = 5000  # Start with 5000 records for testing
    START_DATE = '2024-01-01'
    
    # Create output directory
    import os
    os.makedirs(OUTPUT_DIR, exist_ok=True)
    
    try:
        # Connect to database
        conn = create_connection()
        
        # Extract features
        df = extract_ml_features(conn, limit=LIMIT, start_date=START_DATE)
        
        # Engineer features
        df = engineer_features(df)
        
        # Add aggregates
        df = add_carrier_plan_stats(df)
        
        # Clean data
        df = clean_data(df)
        
        # Save to CSV
        timestamp = datetime.now().strftime('%Y%m%d_%H%M%S')
        output_path = f"{OUTPUT_DIR}/ml_features_{timestamp}.csv"
        df.to_csv(output_path, index=False)
        print(f"\n💾 Features saved: {output_path}")
        print(f"   Shape: {df.shape[0]:,} rows × {df.shape[1]} columns")
        
        # Generate data dictionary
        generate_data_dictionary(df, output_path)
        
        # Summary statistics
        print("\n📊 Summary Statistics:")
        print(f"   Date range: {df['ServiceDate'].min()} to {df['ServiceDate'].max()}")
        print(f"   Unique claims: {df['ClaimId'].nunique():,}")
        print(f"   Unique carriers: {df['CarrierName'].nunique():,}")
        print(f"   Unique procedures: {df['ProcedureCode'].nunique():,}")
        print(f"   Avg payment rate: {df['PaymentRate'].mean():.1%}")
        print(f"   Adjustment rate: {df['HasAdjustment'].mean():.1%}")
        print(f"   Outstanding rate: {df['HasOutstanding'].mean():.1%}")
        
        print("\n✅ Feature extraction complete!")
        print(f"\n📁 Output files:")
        print(f"   - {output_path}")
        print(f"   - {output_path.replace('.csv', '_dictionary.json')}")
        
        conn.dispose()  # Close SQLAlchemy engine
        
    except Exception as e:
        print(f"\n❌ Error during extraction: {e}")
        raise

if __name__ == "__main__":
    main()
