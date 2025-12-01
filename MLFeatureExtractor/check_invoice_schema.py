"""Quick script to check InvoiceInsuranceDet table schema"""
import pymssql

conn = pymssql.connect(
    server='USAWSSTGWALDB20.awsnonprod.local',
    user='ai_ml',
    password='Eyefinity@2025',
    database='blink_copy'
)

cursor = conn.cursor()

# Get InvoiceInsuranceDet columns
print("InvoiceInsuranceDet columns:")
cursor.execute("""
    SELECT COLUMN_NAME, DATA_TYPE 
    FROM INFORMATION_SCHEMA.COLUMNS 
    WHERE TABLE_NAME = 'InvoiceInsuranceDet' 
    ORDER BY ORDINAL_POSITION
""")
for row in cursor.fetchall():
    print(f"  {row[0]}: {row[1]}")

print("\nSample row from InvoiceInsuranceDet:")
cursor.execute("SELECT TOP 1 * FROM InvoiceInsuranceDet WHERE Retail > 0")
columns = [desc[0] for desc in cursor.description]
row = cursor.fetchone()
if row:
    for col, val in zip(columns, row):
        print(f"  {col}: {val}")

conn.close()
