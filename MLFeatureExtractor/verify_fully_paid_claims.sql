-- ================================================================
-- VERIFY FULLY PAID CLAIMS - Compare with UI
-- ================================================================
-- Run this query to get payment details for specific claims
-- Then compare with Eyefinity UI to confirm which field is "Amount Paid"
-- ================================================================

SELECT 
    bc.ClaimId,
    bc.ServiceDate,
    bcd.CarrierName,
    bcd.PlanName,
    li.LineItemId,
    li.CurrentState,
    bld.ProcedureCode,
    li.ItemDescription,
    
    -- Billing Amounts (what we're currently extracting)
    bld.Charge AS Charge,
    bld.Receivable AS BLD_Receivable,
    iid.Retail AS RetailPrice,
    iid.Allowance AS AllowedAmount,
    iid.Copay AS CopayAmount,
    iid.Receivable AS IID_Receivable_BilledAmount,
    
    -- ACTUAL PAYMENTS from BillingTransaction (what we need to add!)
    ISNULL(SUM(CASE WHEN bt.TransTypeId = 1 THEN bt.Amount ELSE 0 END), 0) AS InsurancePayment_ACTUAL,
    ISNULL(SUM(CASE WHEN bt.TransTypeId = 2 THEN bt.Amount ELSE 0 END), 0) AS PatientPayment_ACTUAL,
    ISNULL(SUM(CASE WHEN bt.TransTypeId NOT IN (1,2) THEN bt.Amount ELSE 0 END), 0) AS Adjustments,
    
    -- Current AR Balances (should be 0 for fully paid)
    ISNULL(ar.InsAR, 0) AS InsAR,
    ISNULL(ar.PatAR, 0) AS PatAR,
    
    -- Calculated fields (what we're using now - may not be accurate!)
    (iid.Allowance - iid.Copay) AS Calculated_InsuranceBenefit,
    (iid.Retail - (iid.Allowance - iid.Copay)) AS Calculated_PatientResp

FROM BillingClaim bc WITH (NOLOCK)
INNER JOIN BillingClaimData bcd WITH (NOLOCK) ON bcd.ClaimId = bc.ClaimId AND bcd.IsCurrent = 1
INNER JOIN BillingClaimLineItem li WITH (NOLOCK) ON li.ClaimId = bc.ClaimId
INNER JOIN BillingLineDetails bld WITH (NOLOCK) ON bld.LineItemId = li.LineItemId AND bld.IsCurrent = 1
LEFT JOIN BillingTransaction bt WITH (NOLOCK) ON bt.LineItemId = li.LineItemId
LEFT JOIN BillingLineItemCurrentAR ar WITH (NOLOCK) ON ar.LineItemId = li.LineItemId
LEFT JOIN InvoiceDet invd WITH (NOLOCK) ON invd.OrderNum = li.OrderNum AND invd.LineNum = li.InvoiceDetailLineNum
LEFT JOIN InvoiceInsuranceDet iid WITH (NOLOCK) ON iid.InvoiceDetailID = invd.ID

WHERE bc.ClaimId IN (
    -- Sample ClaimIds from extraction for verification
    35563937,  -- EYEMED - Progressive + Shoreview Digital
    35563376,  -- EYEMED - Acuvue Vita
    35562498,  -- EYEMED - Progressive + add-ons
    35562394,  -- EYEMED - Ray-Ban Frame + Progressive
    35562311,  -- EYEMED - Classic Frame + Bi-Focal
    6636335    -- Example from earlier (if still exists)
)

GROUP BY 
    bc.ClaimId, bc.ServiceDate, bcd.CarrierName, bcd.PlanName,
    li.LineItemId, li.CurrentState, li.ItemDescription,
    bld.ProcedureCode, bld.Charge, bld.Receivable,
    iid.Retail, iid.Allowance, iid.Copay, iid.Receivable,
    ar.InsAR, ar.PatAR

ORDER BY bc.ClaimId, li.LineItemId;

-- ================================================================
-- VERIFICATION CHECKLIST:
-- ================================================================
-- 1. Run this query when DB is available
-- 2. For each ClaimId, open in Eyefinity UI
-- 3. Compare these fields with UI:
--    a) InsurancePayment_ACTUAL vs "Amount Paid" in UI
--    b) AllowedAmount vs "Allowance" in UI
--    c) CopayAmount vs "Copay" in UI
--    d) RetailPrice vs "Retail" in UI
--    e) InsAR + PatAR should = $0.00 for "Fully Paid"
-- 4. Confirm which field matches "Amount Paid" shown in UI
-- ================================================================
