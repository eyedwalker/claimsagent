-- Quick schema check for BillingLineDetails
SELECT TOP 5
    COLUMN_NAME,
    DATA_TYPE,
    CHARACTER_MAXIMUM_LENGTH
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME = 'BillingLineDetails'
ORDER BY ORDINAL_POSITION;

-- Also check InsPlan for carrier/plan mapping
SELECT TOP 5
    COLUMN_NAME,
    DATA_TYPE
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME = 'InsPlan'
AND COLUMN_NAME IN ('ID', 'CarrierCode', 'PlanName', 'PlanCode')
ORDER BY ORDINAL_POSITION;

-- Check what columns BillingLineDetails actually has
SELECT TOP 1 * FROM BillingLineDetails WHERE IsCurrent = 1;
