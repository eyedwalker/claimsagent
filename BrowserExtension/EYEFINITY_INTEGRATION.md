# 🔗 Eyefinity GetOrderPricing Integration

## Complete Data Flow

The browser extension now integrates deeply with Eyefinity's actual pricing API to provide retail vs ML insurance pricing comparison.

---

## 📊 Eyefinity Data Structure

### Response Format
```json
{
  "Summary": [...],           // Line items with retail prices
  "Details": [...],           // Full item details with types
  "MaterialCopayDetails": [...],
  "IsRetailOnly": false,
  "ServerErrorMessages": "...",
  ...
}
```

### Details Array (Primary Source)
Each item has:
- **ItemId**: Unique identifier for lookup
- **ItemTypeId**: Category code
  - `1` = Frame
  - `8` = Lens (group header)
  - `9` = Lens Base Type (Single Vision, Progressive, Bifocal)
  - `10` = Material Addon (Polycarbonate, High Index)
  - `11` = Style Addon
  - `12` = Color/Coat Addon (AR, Photochromic)
  - `16` = Extras/Treatments
- **IsFrame / IsLens / IsExtra**: Boolean flags
- **RetailPrice**: Eyefinity's retail price
- **ItemName**: Product name

---

## 🔄 Processing Flow

### 1. **Interception**
```javascript
// Fetch interceptor catches GetOrderPricing API call
window.fetch = async function(url, options) {
  if (url.includes('/OrderPricing/GetOrderPricing')) {
    // Intercept both request and response
  }
}
```

### 2. **Parsing**
```javascript
function parseEyefinityResponse(eyefinityData, originalRequest) {
  // Map ItemTypeId → Procedure Code
  // V2020 = Frames (ItemTypeId: 1, IsFrame: true)
  // V2100 = Single Vision (ItemTypeId: 9, "single vision")
  // V2781 = Progressive (ItemTypeId: 9, "progressive")
  // V2784 = Polycarbonate (ItemTypeId: 10, "polycarbonate")
  // V2750 = AR Coating (ItemTypeId: 12, "anti-reflect")
  // V2755 = Photochromic (ItemTypeId: 12, "photochromic")
}
```

### 3. **Mapping**
```javascript
// Match Eyefinity items to procedure codes
const items = [
  {
    itemId: 1419688,
    itemName: "Nike 4015 Red 50/19/135",
    procedureCode: "V2020",
    description: "Frames",
    retailPrice: 284.85
  },
  {
    itemId: 5,
    itemName: "Single Vision",
    procedureCode: "V2100",
    description: "Single Vision Lenses",
    retailPrice: 60.00
  },
  {
    itemId: 11,
    itemName: "Polycarbonate",
    procedureCode: "V2784",
    description: "Polycarbonate Lenses",
    retailPrice: 80.00
  }
]
```

### 4. **ML Prediction**
```javascript
// Send enhanced order data to ML service
POST /api/pricing/predict
{
  orderType: "E",
  items: [...],
  products: {
    hasFrame: true,
    hasSingleVision: true,
    hasPolycarbonate: true,
    totalRetail: 432.85
  },
  eyeglassDetail: {...}
}
```

### 5. **Response Enhancement**
```javascript
// Match ML predictions with retail items
mlPricing.lineItems.forEach(mlItem => {
  const eyefinityItem = items.find(
    ei => ei.procedureCode === mlItem.procedureCode
  );
  mlItem.retailPrice = eyefinityItem.retailPrice;
  mlItem.eyefinityItemId = eyefinityItem.itemId;
});
```

### 6. **Display**
Show side-by-side comparison:
```
┌──────────────────────────────────────┐
│ V2020 - Frames                       │
├──────────────────────────────────────┤
│ Retail Price:      $284.85 ⌫         │
│ ML Predicted:      $130.00           │
│ 💰 Savings:         $154.85          │
├──────────────────────────────────────┤
│ Insurance Pays:    $130.00           │
│ Patient Pays:      $0.00             │
└──────────────────────────────────────┘

┌──────────────────────────────────────┐
│ V2100 - Single Vision Lenses         │
├──────────────────────────────────────┤
│ Retail Price:      $60.00 ⌫          │
│ ML Predicted:      $55.00            │
│ 💰 Savings:         $5.00            │
├──────────────────────────────────────┤
│ Insurance Pays:    $55.00            │
│ Patient Pays:      $0.00             │
└──────────────────────────────────────┘
```

---

## 🎯 Procedure Code Mapping

### Frames (ItemTypeId: 1)
- **V2020** - Frames

### Lenses (ItemTypeId: 9)
- **V2100** - Single Vision Lenses
- **V2200** - Bifocal Lenses
- **V2781** - Progressive Lenses

### Materials (ItemTypeId: 10)
- **V2784** - Polycarbonate Lenses

### Coatings (ItemTypeId: 12)
- **V2750** - Anti-Reflective Coating
- **V2755** - Photochromic Lenses

---

## 📈 What You Get

### **1. Overall Comparison**
```
💰 Price Comparison
Retail Price:        $432.85
ML Predicted Total:  $353.59
Estimated Savings:   $79.26
```

### **2. Per-Item Breakdown**
Each procedure shows:
- Eyefinity retail price (strikethrough)
- ML predicted insurance pricing
- Savings amount
- Insurance vs patient split

### **3. Complete Transparency**
- ItemId tracking (1419688 = "Nike 4015 Red")
- Procedure code mapping (V2020 = Frames)
- Retail from Eyefinity
- ML prediction from trained model
- Dollar-for-dollar comparison

---

## 🔍 Console Output

When testing, you'll see:
```javascript
🎯 Intercepted GetOrderPricing API call: https://...
📦 Parsed Order Data: {...}
✅ GetOrderPricing Response: {Summary: [...], Details: [...]}
📋 Mapped items to procedure codes: [
  {itemId: 1419688, procedureCode: "V2020", retailPrice: 284.85},
  {itemId: 5, procedureCode: "V2100", retailPrice: 60.00},
  {itemId: 11, procedureCode: "V2784", retailPrice: 80.00}
]
📊 Enhanced Order Data: {...}
🚀 Triggering ML pricing with Eyefinity data...
✅ ML Pricing received: {lineItems: [...], retailComparison: {...}}
```

---

## 🚀 Usage

1. **Load Extension** in Chrome
2. **Navigate to Eyefinity** order page
3. **Build/modify order** (add frame, lenses, options)
4. **Eyefinity calls GetOrderPricing** (automatic)
5. **Extension intercepts** response
6. **ML service predicts** insurance pricing
7. **Overlay shows** retail vs ML comparison

---

## 💡 Key Benefits

- ✅ **Automatic** - No manual data entry
- ✅ **Real-time** - Updates as order changes
- ✅ **Accurate** - Uses exact Eyefinity product data
- ✅ **Transparent** - Shows retail vs insurance pricing
- ✅ **ItemId Tracking** - Links to actual inventory items
- ✅ **Procedure Codes** - Standard HCPCS/CPT codes
- ✅ **Dollar Savings** - Clear cost comparison

---

## 🎉 Result

**Complete pricing intelligence directly in Eyefinity!**

You see exactly what the patient will pay with insurance vs retail, item-by-item, powered by ML predictions trained on historical claim data.
