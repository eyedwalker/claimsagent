-- Find claims with multiple revisions and adjustments/write-offs

-- Claims with multiple line item versions (revisions)
SELECT TOP 10
    bc.ClaimId,
    bc.ServiceDate,
    COUNT(DISTINCT bld.LineDetailId) as TotalVersions,
    COUNT(DISTINCT CASE WHEN bld.IsCurrent = 1 THEN bld.LineDetailId END) as CurrentVersions,
    COUNT(DISTINCT CASE WHEN bld.IsCurrent = 0 THEN bld.LineDetailId END) as OldVersions,
    COUNT(DISTINCT bt.TransId) as TotalTransactions,
    COUNT(DISTINCT CASE WHEN bt.TransTypeId IN (3,4,5) THEN bt.TransId END) as AdjustmentTransactions
FROM BillingClaim bc WITH (NOLOCK)
INNER JOIN BillingClaimLineItem li WITH (NOLOCK) ON li.ClaimId = bc.ClaimId
INNER JOIN BillingLineDetails bld WITH (NOLOCK) ON bld.LineItemId = li.LineItemId
LEFT JOIN BillingTransaction bt WITH (NOLOCK) ON bt.LineItemId = li.LineItemId
WHERE bc.ServiceDate >= '2024-01-01'
GROUP BY bc.ClaimId, bc.ServiceDate
HAVING COUNT(DISTINCT bld.LineDetailId) > COUNT(DISTINCT li.LineItemId)  -- More versions than line items = revisions
    AND COUNT(DISTINCT CASE WHEN bt.TransTypeId IN (3,4,5) THEN bt.TransId END) > 0  -- Has adjustments/write-offs
ORDER BY COUNT(DISTINCT bld.LineDetailId) DESC, COUNT(DISTINCT CASE WHEN bt.TransTypeId IN (3,4,5) THEN bt.TransId END) DESC;

-- Get details of interesting claims
SELECT TOP 20
    bc.ClaimId,
    bc.ServiceDate,
    bcd.CarrierName,
    bcd.PlanName,
    li.LineItemId,
    COUNT(bld.LineDetailId) as VersionCount,
    STRING_AGG(CAST(bld.ProcedureCode AS VARCHAR), ', ') as ProcedureCodes,
    COUNT(CASE WHEN bt.TransTypeId = 3 THEN 1 END) as Adjustments,
    COUNT(CASE WHEN bt.TransTypeId = 4 THEN 1 END) as WriteOffs
FROM BillingClaim bc WITH (NOLOCK)
INNER JOIN BillingClaimData bcd WITH (NOLOCK) ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
INNER JOIN BillingClaimLineItem li WITH (NOLOCK) ON li.ClaimId = bc.ClaimId
INNER JOIN BillingLineDetails bld WITH (NOLOCK) ON bld.LineItemId = li.LineItemId
LEFT JOIN BillingTransaction bt WITH (NOLOCK) ON bt.LineItemId = li.LineItemId AND bt.TransTypeId IN (3,4,5)
WHERE bc.ServiceDate >= '2024-01-01'
GROUP BY bc.ClaimId, bc.ServiceDate, bcd.CarrierName, bcd.PlanName, li.LineItemId
HAVING COUNT(bld.LineDetailId) > 1  -- Has multiple versions
    OR COUNT(CASE WHEN bt.TransTypeId IN (3,4) THEN 1 END) > 0  -- Has adjustments/write-offs
ORDER BY COUNT(bld.LineDetailId) DESC, COUNT(CASE WHEN bt.TransTypeId IN (3,4) THEN 1 END) DESC;
