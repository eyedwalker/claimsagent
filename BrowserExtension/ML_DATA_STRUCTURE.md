# 📊 ML Pricing Data Structure

## Complete Data Breakdown

Your ML pricing now includes **per-procedure line items** with detailed pricing for each product/service.

---

## 📦 Response Structure

```json
{
  // Summary Totals
  "estimatedInsurancePayment": 353.59,
  "estimatedPatientPayment": 0.00,
  "estimatedTotalPayment": 353.59,
  
  // Overall Confidence
  "confidence": 0.75,
  
  // Insurance Details
  "carrierName": "VSP",
  "planName": "VSP CHOICE",
  
  // ML Model Info
  "modelUsed": "XGBoost",
  
  // Procedure Codes (summary)
  "procedureCodesUsed": ["V2020", "V2100"],
  
  // 🆕 DETAILED LINE ITEMS - Per-Procedure Breakdown
  "lineItems": [
    {
      "procedureCode": "V2020",
      "description": "Frames",
      "insurancePayment": 130.00,
      "patientPayment": 0.00,
      "totalPayment": 130.00,
      "confidence": 0.80
    },
    {
      "procedureCode": "V2100",
      "description": "Single Vision Lenses - Spherical",
      "insurancePayment": 223.59,
      "patientPayment": 0.00,
      "totalPayment": 223.59,
      "confidence": 0.70
    }
  ],
  
  // Explanation
  "pricingNotes": "ML prediction based on 2 procedure code(s) for E order..."
}
```

---

## 🔍 Procedure Code Mapping

### **Eyeglass Products**

| Code | Product/Service | Description |
|------|----------------|-------------|
| V2020 | Frames | Eyeglass frames |
| V2100 | Single Vision | Single vision lenses - spherical |
| V2200 | Bifocal | Bifocal lenses |
| V2300 | Trifocal | Trifocal lenses |
| V2781 | Progressive | Progressive lenses |

### **Lens Enhancements**

| Code | Enhancement | Description |
|------|-------------|-------------|
| V2750 | AR Coating | Anti-reflective coating |
| V2784 | Polycarbonate | Polycarbonate material |
| V2755 | Photochromic | Transitions/photochromic lenses |

### **Contact Lenses**

| Code | Product | Description |
|------|---------|-------------|
| V2500 | CL Fitting | Contact lens fitting |
| V2530 | Conventional | Conventional contact lenses |
| V2531 | Disposable | Disposable contact lenses |

### **Eye Exams**

| Code | Exam Type | Description |
|------|-----------|-------------|
| 92004 | Comprehensive | Comprehensive eye exam |
| 92012 | Routine | Routine eye exam |
| 92014 | Follow-up | Follow-up eye exam |

---

## 💡 How to View the Data

### **1. Browser Console (Full JSON)**

Press **F12** → **Console**:

```javascript
✅ ML Pricing received: {
  carrierName: "VSP",
  confidence: 0.75,
  estimatedInsurancePayment: 353.59,
  lineItems: [
    {
      procedureCode: "V2020",
      description: "Frames",
      insurancePayment: 130.00,
      patientPayment: 0.00,
      totalPayment: 130.00,
      confidence: 0.80
    },
    // ... more items
  ]
}
```

### **2. UI Overlay (Visual Breakdown)**

The overlay now shows:

```
╔════════════════════════════════════════════╗
║   🤖 ML Pricing Assistant                  ║
╠════════════════════════════════════════════╣
║ Insurance Payment:  $353.59                ║
║ Patient Payment:    $0.00                  ║
║ Total Expected:     $353.59                ║
╠════════════════════════════════════════════╣
║ 📋 Procedure Breakdown:                    ║
║                                            ║
║ ┌──────────────────────────────────────┐  ║
║ │ V2020 - Frames                       │  ║
║ │ Insurance: $130.00                   │  ║
║ │ Patient:   $0.00                     │  ║
║ │ Total:     $130.00                   │  ║
║ └──────────────────────────────────────┘  ║
║                                            ║
║ ┌──────────────────────────────────────┐  ║
║ │ V2100 - Single Vision Lenses         │  ║
║ │ Insurance: $223.59                   │  ║
║ │ Patient:   $0.00                     │  ║
║ │ Total:     $223.59                   │  ║
║ └──────────────────────────────────────┘  ║
╚════════════════════════════════════════════╝
```

### **3. Network Tab (API Response)**

**F12** → **Network** → Find `predict` → **Response**

See complete JSON structure with all line items.

---

## 📈 Data Hierarchy

```
Order
  └── OrderPricingResult
       ├── Summary Totals
       │    ├── estimatedInsurancePayment
       │    ├── estimatedPatientPayment
       │    └── estimatedTotalPayment
       │
       ├── Insurance Info
       │    ├── carrierName
       │    └── planName
       │
       ├── ML Model Info
       │    ├── modelUsed
       │    ├── confidence
       │    └── pricingNotes
       │
       └── Line Items (Array)
            └── ProcedureLineItem
                 ├── procedureCode (e.g., "V2020")
                 ├── description (e.g., "Frames")
                 ├── insurancePayment
                 ├── patientPayment
                 ├── totalPayment
                 └── confidence
```

---

## 🎯 Key Points

1. ✅ **Per-Procedure Detail** - See exactly what each product/service costs
2. ✅ **Insurance vs Patient** - Breakdown by payer for each item
3. ✅ **Human-Readable** - Descriptions instead of just codes
4. ✅ **Individual Confidence** - Confidence score per procedure
5. ✅ **Aggregated Totals** - Summary at the top, details below

---

## 🔄 Next Steps

1. **Reload Extension**: Go to `chrome://extensions/` → Reload extension
2. **Test on Eyefinity**: Build an order and watch for `GetOrderPricing` API call
3. **View Results**: See detailed line-item breakdown in the overlay
4. **Inspect Data**: Use browser console to see full JSON structure

---

## 📝 Example Output

For an eyeglass order with frames and single vision lenses:

```json
{
  "estimatedInsurancePayment": 353.59,
  "estimatedPatientPayment": 0.00,
  "estimatedTotalPayment": 353.59,
  "confidence": 0.75,
  "carrierName": "VSP",
  "planName": "VSP CHOICE",
  "procedureCodesUsed": ["V2020", "V2100"],
  "lineItems": [
    {
      "procedureCode": "V2020",
      "description": "Frames",
      "insurancePayment": 130.00,
      "patientPayment": 0.00,
      "totalPayment": 130.00,
      "confidence": 0.80
    },
    {
      "procedureCode": "V2100",
      "description": "Single Vision Lenses - Spherical",
      "insurancePayment": 223.59,
      "patientPayment": 0.00,
      "totalPayment": 223.59,
      "confidence": 0.70
    }
  ],
  "pricingNotes": "ML prediction based on 2 procedure code(s) for E order. Pricing based on historical carrier/plan payment patterns.",
  "modelUsed": "XGBoost"
}
```

---

## 🎉 You Now Have Complete Visibility!

Every product, every service, every dollar - fully transparent and ML-predicted! 💰
