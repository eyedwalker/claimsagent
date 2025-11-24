-- Query to get actual column names from InvoiceInsuranceDet table
SELECT TOP 1
    COLUMN_NAME,
    DATA_TYPE,
    CHARACTER_MAXIMUM_LENGTH
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME = 'InvoiceInsuranceDet'
    AND TABLE_SCHEMA = 'dbo'
ORDER BY ORDINAL_POSITION;

-- Also get a sample row to see data
SELECT TOP 1 *
FROM InvoiceInsuranceDet WITH (NOLOCK)
WHERE LineItemId IS NOT NULL;
