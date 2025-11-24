# Claims Assistant - Browser Extension

ML-powered real-time pricing for eyeglass orders in Eyefinity.

## Features

- ✅ **Real-Time Pricing**: Get ML predictions as you build orders
- 🤖 **Intelligent Detection**: Automatically extracts order details from Eyefinity
- 📊 **Confidence Scores**: See prediction confidence levels
- 🔄 **Auto-Refresh**: Updates pricing when order changes
- 💰 **Detailed Breakdown**: Insurance vs Patient payment estimates

## Installation

### 1. Prerequisites

Make sure these are running:

```bash
# ML Prediction Service (port 5001)
cd MLModelTraining
python3 ml_prediction_service.py 5001

# Dashboard API (port 5033)
cd ClaimsMLDashboard
dotnet run
```

### 2. Load Extension in Chrome

1. Open Chrome and go to `chrome://extensions/`
2. Enable **Developer mode** (toggle in top-right)
3. Click **Load unpacked**
4. Select the `BrowserExtension` folder
5. The Claims Assistant icon should appear in your toolbar

### 3. Grant Permissions

When prompted, grant the extension permission to access:
- `https://pm-ci.eyefinity.com`
- `http://localhost:5033`

## Usage

1. **Navigate to Eyefinity Order Page**
   - Go to an eyeglass order page in Eyefinity
   - Example: `https://pm-ci.eyefinity.com/EPM/Patient/EyeglassOrder?Id=...`

2. **View ML Pricing**
   - The pricing overlay will automatically appear on the right side
   - It shows:
     - Estimated Insurance Payment
     - Estimated Patient Payment
     - Total Expected Payment
     - Confidence Score
     - Procedure Codes Used

3. **Interact with Overlay**
   - **Close**: Click the `×` button
   - **Refresh**: Click the `🔄 Refresh Pricing` button
   - **Auto-updates**: Pricing refreshes when order details change

## Architecture

```
Eyefinity Page
    ↓ (Order Data Extraction)
Content Script (content.js)
    ↓ (POST /api/pricing/predict)
Dashboard API (PricingController)
    ↓ (Order → ML Request)
OrderPricingService
    ↓ (Procedure Codes → Predictions)
ML Prediction Service
    ↓ (XGBoost Models)
Pricing Result
    ↓ (Display in Overlay)
User sees ML Pricing
```

## Data Flow

### 1. Order Data Extraction
```javascript
{
  PatientInternalId: 7190114,
  OrderType: "E",
  OrderDate: "2025-11-23T00:11:17.906Z",
  EyeglassDetail: {
    EyeglassOrderType: 1,
    HasProgressiveLens: true,
    HasAntiReflectiveCoating: true,
    ...
  }
}
```

### 2. ML Pricing Response
```json
{
  "estimatedInsurancePayment": 368.50,
  "estimatedPatientPayment": 45.20,
  "estimatedTotalPayment": 413.70,
  "confidence": 0.78,
  "carrierName": "VSP",
  "planName": "VSP CHOICE",
  "procedureCodesUsed": ["V2020", "V2781", "V2750", "V2784"],
  "pricingNotes": "ML prediction based on 4 procedure codes..."
}
```

## Files

- **manifest.json** - Extension configuration
- **content.js** - Main logic (extracts data, calls API, shows overlay)
- **pricing-overlay.css** - Overlay UI styling
- **background.js** - Background service worker
- **popup.html** - Extension popup UI
- **icons/** - Extension icons

## Troubleshooting

### Overlay Not Appearing

1. Check console for errors (F12 → Console)
2. Verify dashboard is running: `http://localhost:5033`
3. Verify ML service is running: `http://localhost:5001`
4. Check CORS errors - dashboard must allow `pm-ci.eyefinity.com`

### API Errors

```bash
# Check dashboard logs
cd ClaimsMLDashboard
dotnet run

# Look for:
# - Pricing request received
# - ML prediction errors
# - CORS violations
```

### ML Service Errors

```bash
# Check ML service logs
cd MLModelTraining
python3 ml_prediction_service.py 5001

# Look for:
# - 400 Bad Request (missing fields)
# - 500 Internal Server Error (model issues)
# - Missing procedure codes
```

## Development

### Debugging

```javascript
// In browser console (F12)
window.pricingManager.getPricing()  // Manually trigger pricing
window.pricingManager.overlay.show() // Show overlay
window.pricingManager.extractor.extractOrderData() // Test extraction
```

### Modifying Extraction Logic

Edit `content.js` → `OrderDataExtractor` class:

```javascript
extractEyeglassDetails() {
    // Add custom detection logic here
    const details = {
        HasProgressiveLens: this.detectProgressiveLens(),
        // ... more fields
    };
    return details;
}
```

### Styling the Overlay

Edit `pricing-overlay.css` to customize appearance.

## API Endpoints

### POST `/api/pricing/predict`

**Request:**
```json
{
  "PatientInternalId": 7190114,
  "OrderType": "E",
  "EyeglassDetail": { ... }
}
```

**Response:**
```json
{
  "estimatedInsurancePayment": 368.50,
  "estimatedPatientPayment": 45.20,
  "confidence": 0.78,
  "procedureCodesUsed": ["V2020", "V2781"]
}
```

## Configuration

### API Base URL

To change the API endpoint, edit `content.js`:

```javascript
const API_BASE_URL = 'http://localhost:5033/api';
```

### Auto-Refresh Delay

To change how long to wait before refreshing pricing after changes:

```javascript
this.refreshTimer = setTimeout(() => {
    this.getPricing();
}, 2000); // Change to desired milliseconds
```

## Production Deployment

1. **Update API URL** in `content.js` to production dashboard URL
2. **Build Extension** (if using build process)
3. **Package Extension** for Chrome Web Store
4. **Update CORS** in dashboard to allow production Eyefinity domain
5. **Deploy Dashboard** to production server
6. **Ensure ML Service** is accessible from dashboard

## Security Notes

- ⚠️ Extension can only access Eyefinity pages (configured in `manifest.json`)
- ⚠️ API requests use CORS to prevent unauthorized access
- ⚠️ No PHI/PII is stored in the extension
- ⚠️ All data is transmitted over HTTPS in production

## Support

For issues, check:
1. Browser console (F12)
2. Dashboard logs
3. ML service logs
4. Network tab (F12 → Network) for API calls

## Version

**1.0.0** - Initial release with ML pricing integration
