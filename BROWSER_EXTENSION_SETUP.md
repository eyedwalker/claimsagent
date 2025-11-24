# 🤖 Browser Extension Setup Guide

Complete guide to install and use the Claims Assistant browser extension with ML-powered pricing.

---

## 📋 Overview

The browser extension:
- **Extracts** order data from Eyefinity pages
- **Sends** to your local API
- **Gets** ML predictions from the pricing service
- **Shows** real-time pricing in an overlay

---

## ✅ Prerequisites

### 1. ML Prediction Service Running

```bash
cd "/Users/daviwa2@vsp.com/Claims Assistant/MLModelTraining"
python3 ml_prediction_service.py 5001
```

**Verify it's running:**
```bash
curl http://localhost:5001/api/health
# Should return: {"status": "healthy", "model_loaded": true}
```

### 2. Dashboard API Running

```bash
cd "/Users/daviwa2@vsp.com/Claims Assistant/ClaimsMLDashboard"
dotnet run
```

**Verify it's running:**
```bash
curl http://localhost:5033
# Should return HTML or redirect to dashboard
```

### 3. Models Trained

Ensure these files exist:
```bash
ls -la MLModelTraining/models/
# Should see:
# - xgb_insurance.pkl
# - xgb_patient.pkl
# - feature_config.json
# - label_encoders.pkl
# - scaler.pkl
```

---

## 🔧 Installation Steps

### Step 1: Open Chrome Extensions

1. Open Google Chrome
2. Go to `chrome://extensions/`
3. Enable **Developer mode** (toggle in top-right corner)

### Step 2: Load Extension

1. Click **Load unpacked**
2. Navigate to: `/Users/daviwa2@vsp.com/Claims Assistant/BrowserExtension`
3. Click **Select**

### Step 3: Verify Installation

You should see:
- ✅ **Claims Assistant - ML Pricing** in your extensions list
- 🤖 Extension icon in your Chrome toolbar
- Status: **Enabled**

### Step 4: Grant Permissions

If prompted, allow the extension to access:
- `https://pm-ci.eyefinity.com`
- `http://localhost:5033`

---

## 🚀 Usage

### Test on Eyefinity

1. **Navigate to Eyefinity Order Page**
   ```
   https://pm-ci.eyefinity.com/EPM/Patient/EyeglassOrder?Id=7190114&oid=0
   ```

2. **Wait for Overlay**
   - Pricing overlay appears on the right side after ~1-2 seconds
   - Shows loading spinner while fetching ML predictions

3. **View Pricing Results**
   ```
   ╔═══════════════════════════════╗
   ║   🤖 ML Pricing Assistant     ║
   ╠═══════════════════════════════╣
   ║ Insurance Payment: $368.50    ║
   ║ Patient Payment:   $45.20     ║
   ║ Total Expected:    $413.70    ║
   ╠═══════════════════════════════╣
   ║ Carrier:    VSP               ║
   ║ Plan:       VSP CHOICE        ║
   ║ Confidence: 78%               ║
   ║ Codes:      V2020, V2781...   ║
   ╚═══════════════════════════════╝
   ```

### Features

- **🔄 Auto-Refresh**: Changes pricing when you modify the order
- **❌ Close**: Click × to hide overlay
- **🔄 Manual Refresh**: Click refresh button to update
- **💰 Badge**: Shows total price in extension icon

---

## 🔍 How It Works

### Data Flow

```
┌─────────────────────────────────────────────────────────────┐
│                     EYEFINITY ORDER PAGE                     │
│  Nike 4015 Eyeglasses + Progressive Lens + AR Coating       │
└──────────────────────────┬──────────────────────────────────┘
                           │
                           │ Extract Order Data
                           │
                    ┌──────▼──────┐
                    │  content.js │
                    └──────┬──────┘
                           │
                           │ POST /api/pricing/predict
                           │ {PatientId, OrderType, Details...}
                           │
                  ┌────────▼────────┐
                  │ Dashboard API   │
                  │ PricingController│
                  └────────┬────────┘
                           │
                           │ Call OrderPricingService
                           │
              ┌────────────▼────────────┐
              │  OrderPricingService    │
              │  - Map order → procedures│
              │  - Generate ML requests  │
              └────────────┬────────────┘
                           │
                           │ POST /api/predict (for each proc code)
                           │
                    ┌──────▼──────┐
                    │ ML Service  │
                    │ XGBoost     │
                    └──────┬──────┘
                           │
                           │ Predictions
                           │
              ┌────────────▼────────────┐
              │  Aggregate & Return     │
              │  - Ins: $368.50         │
              │  - Pat: $45.20          │
              │  - Confidence: 78%      │
              └────────────┬────────────┘
                           │
                           │
                    ┌──────▼──────┐
                    │  content.js │
                    │  Show Overlay│
                    └─────────────┘
```

### Order Data Extraction

The extension extracts:
```javascript
{
  PatientInternalId: 7190114,        // From URL
  OrderType: "E",                    // Eyeglass
  OrderDate: "2025-11-23...",        // Current date
  EyeglassDetail: {
    EyeglassOrderType: 1,            // Complete pair
    HasProgressiveLens: true,        // Detected from page
    HasAntiReflectiveCoating: true,  // Detected from page
    HasPolycarbonate: true,          // Detected from page
    FrameRetail: 150.00,             // If available
    LensRetail: 200.00               // If available
  }
}
```

### Procedure Code Mapping

Based on order type and details:

**Eyeglass Order (Complete Pair)**
- Frame: `V2020`
- Lens: `V2781` (progressive) or `V2100` (single vision)
- AR Coating: `V2750`
- Polycarbonate: `V2784`

**Result**: 4 ML predictions → Aggregated pricing

---

## 🛠️ Troubleshooting

### Extension Not Loading

**Check Chrome Extensions:**
```
1. Go to chrome://extensions/
2. Find "Claims Assistant"
3. Check for errors
4. Click "Reload" button
```

### Overlay Not Appearing

**Open Browser Console (F12):**
```javascript
// Should see:
✅ Claims Assistant loaded
🚀 Claims Assistant ML Pricing - Initialized
📦 Extracted Order Data: {...}
📡 Requesting pricing from API...
✅ Pricing received: {...}
```

**If you see errors:**

1. **CORS Error**
   ```
   ❌ Access to fetch at 'http://localhost:5033' blocked by CORS
   ```
   **Fix:** Dashboard must be running with CORS enabled
   ```bash
   cd ClaimsMLDashboard
   dotnet run
   ```

2. **API Not Responding**
   ```
   ❌ Failed to fetch
   ```
   **Fix:** Check dashboard is running on port 5033
   ```bash
   lsof -i :5033
   # Should show dotnet process
   ```

3. **ML Service Error**
   ```
   ❌ API Error: 500 - ML prediction failed
   ```
   **Fix:** Check ML service is running
   ```bash
   lsof -i :5001
   # Should show python process
   ```

### Pricing Shows Error

**Check Dashboard Logs:**
```bash
cd ClaimsMLDashboard
dotnet run

# Look for:
# Pricing request received for Patient 7190114
# ML prediction errors
```

**Check ML Service Logs:**
```bash
cd MLModelTraining
python3 ml_prediction_service.py 5001

# Look for:
# POST /api/predict
# Prediction successful
```

### Test API Manually

**Test Pricing Endpoint:**
```bash
curl -X POST http://localhost:5033/api/pricing/predict \
  -H "Content-Type: application/json" \
  -d '{
    "PatientInternalId": 7190114,
    "OrderType": "E",
    "EyeglassDetail": {
      "EyeglassOrderType": 1,
      "HasProgressiveLens": true
    }
  }'
```

**Expected Response:**
```json
{
  "estimatedInsurancePayment": 368.50,
  "estimatedPatientPayment": 45.20,
  "estimatedTotalPayment": 413.70,
  "confidence": 0.78,
  "carrierName": "VSP",
  "planName": "VSP CHOICE",
  "procedureCodesUsed": ["V2020", "V2781", "V2750", "V2784"]
}
```

---

## 🐛 Debugging

### View Extension Console

```
1. Right-click extension icon
2. Select "Inspect popup"
3. Console shows messages from popup.js
```

### View Content Script Console

```
1. Open Eyefinity page
2. Press F12
3. Console shows messages from content.js
```

### View Background Worker Console

```
1. Go to chrome://extensions/
2. Find "Claims Assistant"
3. Click "background page" under "Inspect views"
4. Console shows messages from background.js
```

### Manual Test Commands

```javascript
// In Eyefinity page console (F12):

// Extract order data
window.pricingManager.extractor.extractOrderData()

// Get pricing
window.pricingManager.getPricing()

// Show/hide overlay
window.pricingManager.overlay.show()
window.pricingManager.overlay.hide()
```

---

## 📈 Next Steps

### 1. Test with Real Data

- Navigate to actual Eyefinity orders
- Verify extraction works for different order types
- Check pricing accuracy

### 2. Enhance Extraction

Currently, the extension uses basic detection. Improve by:
- Adding more specific CSS selectors
- Extracting actual frame/lens prices
- Detecting more lens features

### 3. Connect to Database

Update `PricingController.cs`:
```csharp
// Replace mock data with real database calls
private async Task<PatientInfo> GetPatientInfoAsync(int patientId)
{
    // TODO: Query your patient database
    var patient = await _patientRepository.GetByIdAsync(patientId);
    return new PatientInfo
    {
        PatientInternalId = patient.Id,
        Age = CalculateAge(patient.DateOfBirth),
        Sex = patient.Sex
    };
}
```

### 4. Production Deployment

When ready for production:

1. **Update API URL** in `content.js`:
   ```javascript
   const API_BASE_URL = 'https://your-production-api.com/api';
   ```

2. **Update CORS** in `Program.cs`:
   ```csharp
   policy.WithOrigins("https://pm-ci.eyefinity.com", "https://pm.eyefinity.com")
   ```

3. **Package Extension** for Chrome Web Store

4. **Deploy Services** to production servers

---

## 📝 Summary

✅ **Extension Structure:**
- `manifest.json` - Configuration
- `content.js` - Main logic (extraction + API calls)
- `pricing-overlay.css` - UI styling
- `background.js` - Background worker
- `popup.html/js` - Extension popup

✅ **API Endpoint:**
- `POST /api/pricing/predict` - Get ML pricing

✅ **Services Required:**
- ML Prediction Service (port 5001)
- Dashboard API (port 5033)

✅ **Key Files:**
- `/BrowserExtension/*` - Extension files
- `/ClaimsMLDashboard/Controllers/PricingController.cs` - API
- `/ClaimsMLFramework/Application/Services/OrderPricingService.cs` - Pricing logic

---

## 🎉 You're Ready!

1. ✅ Services running
2. ✅ Extension installed
3. ✅ Navigate to Eyefinity order page
4. ✅ See ML pricing overlay

The extension is now live and showing real-time ML-based pricing estimates! 🚀
