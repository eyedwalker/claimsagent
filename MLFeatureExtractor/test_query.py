"""Test the actual extraction query"""
import pymssql
import pandas as pd
from datetime import datetime

print(f"[{datetime.now().strftime('%H:%M:%S')}] Connecting to database...")

conn = pymssql.connect(
    server='USAWSSTGWALDB20.awsnonprod.local',
    user='ai_ml',
    password='Eyefinity@2025',
    database='blink_copy'
)

print(f"[{datetime.now().strftime('%H:%M:%S')}] ✓ Connected!")
print(f"[{datetime.now().strftime('%H:%M:%S')}] Running extraction query (TOP 100)...")

query = """
    SELECT TOP 100
        bc.ClaimId,
        li.LineItemId,
        invd.ID AS InvoiceDetailId,
        
        ISNULL(invd.ItemType, 0) AS ItemTypeId,
        CASE 
            WHEN invd.ItemType = 1 THEN 'Frame'
            WHEN invd.ItemType = 9 THEN 'LensBase'
            WHEN invd.ItemType = 15 THEN 'Coating'
            ELSE 'Other'
        END AS ItemTypeName,
        
        ISNULL(iid.Retail, 0) AS RetailPrice,
        ISNULL(iid.Allowance, 0) AS AllowedAmount,
        ISNULL(iid.Receivable, 0) AS BilledAmount,
        
        bcd.CarrierName,
        bc.ServiceDate
        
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
    
    WHERE bc.ServiceDate >= '2024-01-01'
        AND bcd.CarrierName IS NOT NULL
        AND bld.ProcedureCode IS NOT NULL
        AND invd.ItemType IS NOT NULL
        AND iid.Retail > 0
        
    ORDER BY bc.ServiceDate DESC
"""

try:
    df = pd.read_sql(query, conn)
    print(f"[{datetime.now().strftime('%H:%M:%S')}] ✓ Query successful!")
    print(f"[{datetime.now().strftime('%H:%M:%S')}] Extracted {len(df)} rows")
    print(f"\nSample data:")
    print(df.head())
    print(f"\nItem types found: {df['ItemTypeName'].unique()}")
    print(f"Carriers found: {df['CarrierName'].nunique()}")
    
except Exception as e:
    print(f"[{datetime.now().strftime('%H:%M:%S')}] ✗ Error: {e}")
    import traceback
    traceback.print_exc()

conn.close()
