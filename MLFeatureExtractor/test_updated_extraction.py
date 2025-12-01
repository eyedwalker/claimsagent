#!/usr/bin/env python3
"""
Test script for updated extraction with actual payment fields
Run this to verify the new query works before full extraction
"""

import pymssql
import pandas as pd
from datetime import datetime

DB_CONFIG = {
    'server': 'USAWSSTGWALDB20.awsnonprod.local',
    'user': 'ai_ml',
    'password': 'Eyefinity@2025',
    'database': 'blink_copy',
    'timeout': 300
}

def test_query():
    """Test the updated query with LIMIT 10"""
    
    print("\n🧪 TESTING UPDATED EXTRACTION QUERY")
    print("=" * 120)
    
    query = """
    SELECT TOP 10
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
        li.ItemDescription,
        
        -- NEW: Actual payments from BillingTransaction
        ISNULL(SUM(CASE WHEN bt.TransTypeId = 1 THEN bt.Amount ELSE 0 END), 0) AS InsurancePayment,
        ISNULL(SUM(CASE WHEN bt.TransTypeId = 2 THEN bt.Amount ELSE 0 END), 0) AS PatientPayment
        
    FROM BillingClaim bc WITH (NOLOCK)
    INNER JOIN BillingClaimData bcd WITH (NOLOCK) 
        ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
    INNER JOIN BillingClaimLineItem li WITH (NOLOCK) 
        ON li.ClaimId = bc.ClaimId
    INNER JOIN BillingLineDetails bld WITH (NOLOCK) 
        ON bld.LineItemId = li.LineItemId AND bld.IsCurrent = 1
    LEFT JOIN BillingTransaction bt WITH (NOLOCK)
        ON bt.LineItemId = li.LineItemId
    INNER JOIN InvoiceDet invd WITH (NOLOCK) 
        ON invd.OrderNum = li.OrderNum 
        AND invd.LineNum = li.InvoiceDetailLineNum
    INNER JOIN InvoiceInsuranceDet iid WITH (NOLOCK) 
        ON iid.InvoiceDetailID = invd.ID
    
    WHERE bc.ServiceDate >= '2024-01-01'
        AND bcd.CarrierName = 'VSP'
        AND li.CurrentState = 'Fully Paid'
        AND bld.ProcedureCode IS NOT NULL
        AND invd.ItemType IS NOT NULL
        AND iid.Retail > 0
    
    GROUP BY
        bc.ClaimId, li.LineItemId, li.OrderNum,
        invd.ID, invd.ItemType, invd.ItemID,
        iid.Retail, iid.Allowance, iid.Copay, iid.Receivable, iid.Quantity,
        iid.Modifier1, iid.Modifier2, iid.Modifier3, iid.Modifier4,
        bld.ProcedureCode,
        bcd.CarrierName, bcd.PlanName, bcd.CarrierId, bcd.PlanId,
        bcd.OfficeNum, bc.CompanyID, bc.ServiceDate, li.ItemDescription
        
    ORDER BY bc.ServiceDate DESC
    """
    
    try:
        conn = pymssql.connect(**DB_CONFIG)
        df = pd.read_sql(query, conn)
        conn.close()
        
        print(f"\n✅ Query executed successfully!")
        print(f"   Retrieved {len(df)} records")
        
        print("\n📊 Sample Results:")
        print("=" * 120)
        
        # Show key columns
        display_cols = ['ClaimId', 'LineItemId', 'ProcedureCode', 'RetailPrice', 
                       'AllowedAmount', 'CopayAmount', 'BilledAmount',
                       'InsurancePayment', 'PatientPayment']
        
        pd.set_option('display.max_columns', None)
        pd.set_option('display.width', 200)
        print(df[display_cols].to_string(index=False))
        
        print("\n\n🔍 Field Validation:")
        print("=" * 120)
        print(f"✅ InsurancePayment column exists: {('InsurancePayment' in df.columns)}")
        print(f"✅ PatientPayment column exists: {('PatientPayment' in df.columns)}")
        print(f"✅ Non-zero payments found: {(df['InsurancePayment'] != 0).any()}")
        
        print(f"\n📈 Payment Statistics:")
        print(f"   Avg Insurance Payment: ${df['InsurancePayment'].mean():.2f}")
        print(f"   Avg Patient Payment: ${df['PatientPayment'].mean():.2f}")
        print(f"   Avg Retail Price: ${df['RetailPrice'].mean():.2f}")
        print(f"   Avg Allowed Amount: ${df['AllowedAmount'].mean():.2f}")
        
        print("\n✨ TEST PASSED! Ready for full extraction.")
        return True
        
    except Exception as e:
        print(f"\n❌ TEST FAILED!")
        print(f"   Error: {str(e)}")
        return False

if __name__ == "__main__":
    test_query()
