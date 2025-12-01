"""Quick database connection test"""
import pymssql
from datetime import datetime

print(f"[{datetime.now().strftime('%H:%M:%S')}] Testing database connection...")

try:
    conn = pymssql.connect(
        server='USAWSSTGWALDB20.awsnonprod.local',
        user='ai_ml',
        password='Eyefinity@2025',
        database='blink_copy',
        timeout=30
    )
    print(f"[{datetime.now().strftime('%H:%M:%S')}] ✓ Connected to database!")
    
    cursor = conn.cursor()
    
    # Quick test query
    print(f"[{datetime.now().strftime('%H:%M:%S')}] Running test query...")
    cursor.execute("""
        SELECT TOP 5
            invd.ItemType,
            iid.Retail,
            iid.Receivable
        FROM InvoiceDet invd WITH (NOLOCK)
        INNER JOIN InvoiceInsuranceDet iid WITH (NOLOCK) ON iid.InvoiceDetailID = invd.ID
        WHERE invd.ItemType IS NOT NULL
            AND iid.Retail > 0
    """)
    
    rows = cursor.fetchall()
    print(f"[{datetime.now().strftime('%H:%M:%S')}] ✓ Query returned {len(rows)} rows")
    for row in rows:
        print(f"  ItemType={row[0]}, Retail=${row[1]}, Receivable=${row[2]}")
    
    cursor.close()
    conn.close()
    print(f"[{datetime.now().strftime('%H:%M:%S')}] ✓ Test complete!")
    
except Exception as e:
    print(f"[{datetime.now().strftime('%H:%M:%S')}] ✗ Error: {e}")
    import traceback
    traceback.print_exc()
