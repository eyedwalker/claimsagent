# 🔧 Adding New Procedure Codes & Products

## Overview

The system currently supports 7 common procedure codes for eyeglass orders. This guide shows you how to add more products, features, and procedure codes to improve ML predictions.

---

## 📋 Current Supported Codes

| Code | Description | Category | Detection |
|------|-------------|----------|-----------|
| **V2020** | Frames | Base | `IsFrame` or `ItemTypeId === 1` |
| **V2100** | Single Vision Lenses | Base Lens | `itemName.includes('single vision')` |
| **V2200** | Bifocal Lenses | Base Lens | `itemName.includes('bifocal')` |
| **V2781** | Progressive Lenses | Base Lens | `itemName.includes('progressive')` |
| **V2784** | Polycarbonate | Material | `ItemTypeId === 10` + name match |
| **V2750** | Anti-Reflective Coating | Coating | `ItemTypeId === 12` + AR match |
| **V2755** | Photochromic (Transitions) | Coating | `ItemTypeId === 12` + photo match |

---

## ➕ How to Add New Procedure Codes

### **Step 1: Add to Browser Extension Mapping**

Edit `/BrowserExtension/content.js` - `mapEyefinityItemToProcedureCode()`:

```javascript
function mapEyefinityItemToProcedureCode(item) {
    const itemName = (item.ItemName || '').toLowerCase();
    const serviceDesc = (item.ServiceDescription || '').toLowerCase();
    
    // ==========================================
    // EXISTING CODES (keep these)
    // ==========================================
    
    // Frames
    if (item.IsFrame || item.ItemTypeId === 1) {
        return { code: 'V2020', description: 'Frames', retail: item.RetailPrice || 0 };
    }
    
    // Base Lens Types
    if (item.IsLens || item.ItemTypeId === 9) {
        if (itemName.includes('single vision')) {
            return { code: 'V2100', description: 'Single Vision Lenses', retail: item.RetailPrice || 0 };
        }
        if (itemName.includes('progressive')) {
            return { code: 'V2781', description: 'Progressive Lenses', retail: item.RetailPrice || 0 };
        }
        if (itemName.includes('bifocal')) {
            return { code: 'V2200', description: 'Bifocal Lenses', retail: item.RetailPrice || 0 };
        }
        // ✅ ADD: Trifocal lenses
        if (itemName.includes('trifocal')) {
            return { code: 'V2300', description: 'Trifocal Lenses', retail: item.RetailPrice || 0 };
        }
        // ✅ ADD: Lenticular lenses
        if (itemName.includes('lenticular')) {
            return { code: 'V2321', description: 'Lenticular Lenses', retail: item.RetailPrice || 0 };
        }
    }
    
    // Material Addons (ItemTypeId 10)
    if (item.ItemTypeId === 10) {
        if (itemName.includes('polycarbonate')) {
            return { code: 'V2784', description: 'Polycarbonate Lenses', retail: item.RetailPrice || 0 };
        }
        // ✅ ADD: High index lenses
        if (itemName.includes('high index') || itemName.includes('1.67') || itemName.includes('1.74')) {
            return { code: 'V2786', description: 'High Index Lenses', retail: item.RetailPrice || 0 };
        }
        // ✅ ADD: Aspheric lenses
        if (itemName.includes('aspheric')) {
            return { code: 'V2762', description: 'Aspheric Lenses', retail: item.RetailPrice || 0 };
        }
    }
    
    // Coatings & Treatments (ItemTypeId 12)
    if (item.ItemTypeId === 12) {
        if (itemName.includes('photochromic') || itemName.includes('transitions')) {
            return { code: 'V2755', description: 'Photochromic Lenses', retail: item.RetailPrice || 0 };
        }
        if (itemName.includes('anti-reflect') || itemName.includes('ar coat')) {
            return { code: 'V2750', description: 'Anti-Reflective Coating', retail: item.RetailPrice || 0 };
        }
        // ✅ ADD: Scratch resistant coating
        if (itemName.includes('scratch') || itemName.includes('hard coat')) {
            return { code: 'V2761', description: 'Scratch Resistant Coating', retail: item.RetailPrice || 0 };
        }
        // ✅ ADD: UV coating
        if (itemName.includes('uv') && itemName.includes('coat')) {
            return { code: 'V2744', description: 'UV Coating', retail: item.RetailPrice || 0 };
        }
        // ✅ ADD: Mirror coating
        if (itemName.includes('mirror')) {
            return { code: 'V2745', description: 'Mirror Coating', retail: item.RetailPrice || 0 };
        }
    }
    
    // Extras/Treatments (ItemTypeId 16)
    if (item.ItemTypeId === 16 || item.IsExtra) {
        // ✅ ADD: Edge polish
        if (itemName.includes('edge') && itemName.includes('polish')) {
            return { code: 'V2782', description: 'Edge Polish', retail: item.RetailPrice || 0 };
        }
        // ✅ ADD: Prism
        if (itemName.includes('prism')) {
            return { code: 'V2743', description: 'Prism', retail: item.RetailPrice || 0 };
        }
    }
    
    return null;
}
```

---

### **Step 2: Update Product Tracking**

Edit the `parseEyefinityResponse()` function to track new products:

```javascript
const products = {
    // Existing
    hasFrame: false,
    hasSingleVision: false,
    hasProgressive: false,
    hasBifocal: false,
    hasPolycarbonate: false,
    hasAR: false,
    hasPhotochromic: false,
    
    // ✅ ADD: New products
    hasTrifocal: false,
    hasHighIndex: false,
    hasAspheric: false,
    hasScratchCoat: false,
    hasUVCoat: false,
    hasMirrorCoat: false,
    hasEdgePolish: false,
    hasPrism: false,
    
    frameRetail: 0,
    lensRetail: 0,
    totalRetail: 0
};

// Update detection logic
details.forEach(item => {
    if (item.IsGroupHeaderLine || item.IsTotalLine) return;
    
    const itemName = (item.ItemName || '').toLowerCase();
    
    // Existing detections...
    if (item.IsFrame) products.hasFrame = true;
    if (item.IsLens) {
        if (itemName.includes('single vision')) products.hasSingleVision = true;
        if (itemName.includes('progressive')) products.hasProgressive = true;
        if (itemName.includes('bifocal')) products.hasBifocal = true;
        // ✅ ADD
        if (itemName.includes('trifocal')) products.hasTrifocal = true;
    }
    
    // Material addons
    if (itemName.includes('polycarbonate')) products.hasPolycarbonate = true;
    // ✅ ADD
    if (itemName.includes('high index')) products.hasHighIndex = true;
    if (itemName.includes('aspheric')) products.hasAspheric = true;
    
    // Coatings
    if (itemName.includes('anti-reflect') || itemName.includes('ar coat')) products.hasAR = true;
    if (itemName.includes('photochromic') || itemName.includes('transitions')) products.hasPhotochromic = true;
    // ✅ ADD
    if (itemName.includes('scratch')) products.hasScratchCoat = true;
    if (itemName.includes('uv') && itemName.includes('coat')) products.hasUVCoat = true;
    if (itemName.includes('mirror')) products.hasMirrorCoat = true;
    
    // Extras
    // ✅ ADD
    if (itemName.includes('edge') && itemName.includes('polish')) products.hasEdgePolish = true;
    if (itemName.includes('prism')) products.hasPrism = true;
    
    // ... rest of logic
});
```

---

### **Step 3: Update Dashboard API**

Edit `/ClaimsMLFramework/Application/Services/OrderPricingService.cs`:

```csharp
private List<string> DetermineProcedureCodes(OrderPricingRequest request)
{
    var codes = new List<string>();
    
    if (request.OrderType == "E" && request.EyeglassDetail != null)
    {
        var detail = request.EyeglassDetail;
        
        // Frames (if complete pair or frame only)
        if (detail.EyeglassOrderType == 1 || detail.EyeglassOrderType == 2)
        {
            codes.Add("V2020"); // Frames
        }
        
        // Base lens type
        if (detail.HasProgressiveLens)
            codes.Add("V2781"); // Progressive
        else if (detail.HasBifocalLens)
            codes.Add("V2200"); // Bifocal
        else if (detail.HasTrifocalLens) // ✅ ADD
            codes.Add("V2300"); // Trifocal
        else
            codes.Add("V2100"); // Single Vision (default)
        
        // Material upgrades
        if (detail.HasPolycarbonate)
            codes.Add("V2784");
        
        // ✅ ADD: New materials
        if (detail.HasHighIndex)
            codes.Add("V2786");
        
        if (detail.HasAspheric)
            codes.Add("V2762");
        
        // Coatings
        if (detail.HasAntiReflectiveCoating)
            codes.Add("V2750");
            
        if (detail.HasPhotochromicLens)
            codes.Add("V2755");
        
        // ✅ ADD: New coatings
        if (detail.HasScratchResistant)
            codes.Add("V2761");
        
        if (detail.HasUVCoating)
            codes.Add("V2744");
        
        if (detail.HasMirrorCoating)
            codes.Add("V2745");
        
        // ✅ ADD: Extras
        if (detail.HasEdgePolish)
            codes.Add("V2782");
        
        if (detail.HasPrism)
            codes.Add("V2743");
    }
    
    return codes;
}
```

---

### **Step 4: Update Domain Model**

Edit `/ClaimsMLFramework/Domain/OrderPricing.cs`:

```csharp
public class EyeglassOrderDetail
{
    public int EyeglassOrderType { get; set; } // 1=Complete, 2=Frame only, 3=Lens only
    
    // Existing properties
    public bool HasProgressiveLens { get; set; }
    public bool HasBifocalLens { get; set; }
    public bool HasAntiReflectiveCoating { get; set; }
    public bool HasPolycarbonate { get; set; }
    public bool HasPhotochromicLens { get; set; }
    
    // ✅ ADD: New lens types
    public bool HasTrifocalLens { get; set; }
    public bool HasLenticularLens { get; set; }
    
    // ✅ ADD: New materials
    public bool HasHighIndex { get; set; }
    public bool HasAspheric { get; set; }
    
    // ✅ ADD: New coatings
    public bool HasScratchResistant { get; set; }
    public bool HasUVCoating { get; set; }
    public bool HasMirrorCoating { get; set; }
    
    // ✅ ADD: Extras
    public bool HasEdgePolish { get; set; }
    public bool HasPrism { get; set; }
    
    // Retail prices
    public decimal FrameRetail { get; set; }
    public decimal LensRetail { get; set; }
}
```

---

### **Step 5: Train ML Models with New Codes**

Once you have historical data for the new procedure codes in your database:

```bash
# Re-extract features with new codes
cd ClaimsFeatureExtractor
dotnet run

# Retrain general models
cd ../MLModelTraining
python3 train_payment_models.py

# Retrain carrier-specific models
python3 train_carrier_models.py
```

---

## 📊 Complete Procedure Code Reference

### **Vision Codes (CPT/HCPCS)**

#### **Base Lenses**
- `V2100` - Single Vision
- `V2200` - Bifocal
- `V2300` - Trifocal  
- `V2781` - Progressive
- `V2321` - Lenticular

#### **Lens Materials**
- `V2784` - Polycarbonate
- `V2786` - High Index (1.66+)
- `V2762` - Aspheric
- `V2770` - CR-39 Plastic

#### **Coatings & Treatments**
- `V2750` - Anti-Reflective
- `V2755` - Photochromic
- `V2744` - UV Protection
- `V2745` - Mirror Coating
- `V2761` - Scratch Resistant

#### **Extras**
- `V2020` - Frames
- `V2743` - Prism
- `V2782` - Edge Polish/Roll
- `V2785` - Processing (safety edges)

#### **Specialty**
- `V2787` - Tint (solid/gradient)
- `V2788` - Polarized

---

## 🎯 Testing New Codes

### **1. Check Database**
Verify you have historical claims with the new procedure code:

```sql
SELECT 
    ProcedureCode,
    COUNT(*) as ClaimCount,
    AVG(FinalInsPayment) as AvgInsPayment,
    AVG(FinalPatPayment) as AvgPatPayment
FROM HistoricalClaims
WHERE ProcedureCode IN ('V2786', 'V2762', 'V2761') -- New codes
GROUP BY ProcedureCode;
```

### **2. Test Extension**
1. Reload extension
2. Go to Eyefinity order with new product (e.g., High Index lenses)
3. Check console for: `"code": "V2786"` in mapped items
4. Verify ML prediction includes the new code

### **3. Verify ML Response**
Check logs for:
```
Line Item 4:
   - Procedure: V2786 (High Index Lenses)
   - Predicted Insurance: $45.00
   - Predicted Patient: $15.00
```

---

## 🔄 Workflow Summary

```
1. Add detection logic → content.js
   ↓
2. Update product tracking → parseEyefinityResponse()
   ↓
3. Add domain property → EyeglassOrderDetail.cs
   ↓
4. Map to procedure code → OrderPricingService.cs
   ↓
5. Extract historical data → ClaimsFeatureExtractor
   ↓
6. Retrain ML models → train_payment_models.py
   ↓
7. Test with real order → Browser extension
```

---

## 💡 Pro Tips

### **Finding Eyefinity ItemTypeIds**
Check console when order changes to see Eyefinity's item structure:
```javascript
console.log('Item:', item.ItemTypeId, item.ItemName, item.ServiceDescription);
```

Common patterns:
- `ItemTypeId: 1` = Frames
- `ItemTypeId: 9` = Base lens type
- `ItemTypeId: 10` = Material upgrade
- `ItemTypeId: 12` = Coating/tint
- `ItemTypeId: 16` = Extras/treatments

### **Detection Best Practices**
- Use `.toLowerCase()` for case-insensitive matching
- Check both `ItemName` and `ServiceDescription`
- Use specific keywords before generic ones (e.g., "high index" before "index")
- Return early to avoid multiple matches

### **Historical Data Requirements**
For ML model to learn a procedure code, you need:
- **Minimum**: 100+ historical claims
- **Recommended**: 500+ claims for accuracy
- **Ideal**: 1000+ claims across multiple carriers

---

## 📚 Next Steps

1. **Identify** new products you want to support
2. **Find** their procedure codes (CPT/HCPCS)
3. **Add** detection logic to extension
4. **Update** domain models and services
5. **Verify** historical data exists
6. **Retrain** ML models
7. **Test** with live orders

**Your system is now ready to support dozens of additional procedure codes!** 🚀
