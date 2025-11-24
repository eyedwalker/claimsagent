# 🚀 Dashboard + Chrome Extension Installation Guide

Complete step-by-step guide to set up the AI Claims Assistant system.

---

## 📦 **What You're Installing:**

1. **📊 Dashboard** - Real-time analytics web app
2. **🔌 Chrome Extension** - Adds "Analyze with AI" button to Eyefinity
3. **🤖 ML Service** - Python API for predictions (already created)

---

## ⚙️ **Prerequisites:**

- ✅ Chrome browser (latest version)
- ✅ Python 3.9+ with Flask installed
- ✅ ML models trained (from previous steps)

---

## 📊 **Part 1: Install Dashboard**

### Step 1: Open Dashboard

```bash
cd "BrowserAgent/dashboard"
open index.html
```

Or simply double-click `index.html` in Finder.

### Step 2: Bookmark It

The dashboard will open at: `file:///Users/daviwa2@vsp.com/Claims Assistant/BrowserAgent/dashboard/index.html`

**Bookmark this page** for easy access!

### Step 3: Test It

The dashboard shows:
- 📋 Claims analyzed count
- 💡 Total recommendations
- 💰 Potential recovery
- ✅ Acceptance rate
- 📊 Charts by issue type and carrier

**Note:** Initially shows sample data. Real data populates when you use the browser extension.

---

## 🔌 **Part 2: Load Chrome Extension**

### Step 1: Open Chrome Extensions Page

**Method 1:** Type in Chrome address bar:
```
chrome://extensions/
```

**Method 2:** 
1. Click the **3 dots** (⋮) in top-right
2. **More Tools** → **Extensions**

### Step 2: Enable Developer Mode

1. Look for **Developer mode** toggle in top-right
2. **Turn it ON** (blue)

![Developer Mode](https://user-images.githubusercontent.com/sample-dev-mode.png)

### Step 3: Load Unpacked Extension

1. Click **"Load unpacked"** button (top-left)
2. Navigate to: `/Users/daviwa2@vsp.com/Claims Assistant/BrowserAgent/chrome-extension`
3. Click **"Select"**

### Step 4: Verify Installation

You should see:
- **AI Claims Assistant** in your extensions list
- **Version:** 1.0.0
- **🤖 Icon** in your Chrome toolbar

If you don't see the icon in the toolbar:
1. Click the **puzzle piece** icon (🧩)
2. Find **AI Claims Assistant**
3. Click the **pin** icon to keep it visible

### Step 5: Check Permissions

The extension needs:
- ✅ Access to `pm-ci.eyefinity.com` and `pm.eyefinity.com`
- ✅ Access to `localhost:5000` (ML service)
- ✅ Access to `localhost:5002` (Dashboard API)

---

## 🎯 **Part 3: Test the System**

### Test 1: Check Extension Popup

1. Click the **🤖 extension icon** in Chrome toolbar
2. Popup should show:
   - ML Service status
   - Stats (Today: 0, Total: 0)
   - "View Dashboard" button
   - "Settings" button

### Test 2: Visit Eyefinity

1. Go to: `https://pm-ci.eyefinity.com/EPM/Billing`
2. Login with your credentials
3. Navigate to **any claim detail page**
4. You should see a **🤖 "Analyze with AI"** button added to the page!

### Test 3: Analyze a Claim

1. Click the **"Analyze with AI"** button
2. Wait for analysis (5-10 seconds)
3. A **recommendations panel** slides in from the right showing:
   - Issue types detected
   - Priority levels (Critical, High, Medium)
   - Expected recovery amounts
   - Confidence scores

### Test 4: View Dashboard

1. Click **"📊 View Dashboard"** in the recommendations panel
2. Dashboard opens showing your analysis results
3. Filter by priority, carrier, issue type

---

## 🔧 **Part 4: Configure (Optional)**

### Create Extension Icons

The extension needs icons. Create them or use placeholders:

```bash
cd chrome-extension/icons
```

Create 3 PNG files:
- `icon16.png` (16×16)
- `icon48.png` (48×48)
- `icon128.png` (128×128)

**Quick placeholder:**
```bash
mkdir -p icons
# Download or create simple robot emoji icons
```

### Adjust ML Service URL

If your ML service runs on a different port, edit `content.js`:

```javascript
const ML_SERVICE_URL = 'http://localhost:5000';  // Change port here
```

### Customize Element Selectors

If Eyefinity's HTML structure differs, update selectors in `content.js`:

```javascript
function extractClaimData() {
    data.claimNumber = getTextContent('#your-actual-id');
    // Update all selectors to match your Eyefinity version
}
```

---

## 🚦 **Part 5: Start Services**

### Terminal 1: ML Prediction Service

```bash
cd "MLModelTraining"
python ml_prediction_service.py
```

Should show:
```
✓ Models loaded successfully
Starting Flask server on http://localhost:5000
```

### Terminal 2: Dashboard API (Optional)

If you want live dashboard updates:

```bash
cd "BrowserAgent/dashboard"
python -m http.server 5002
```

---

## 📸 **Visual Guide:**

### What You'll See:

#### 1. Eyefinity with Extension Button
```
┌─────────────────────────────────────┐
│  Claim Detail: #6638786             │
│  ┌──────────────────┐               │
│  │ 🤖 Analyze with AI│  ← NEW BUTTON│
│  └──────────────────┘               │
│                                     │
│  Patient: John Doe                  │
│  Carrier: EYEMED                    │
│  ...                                │
└─────────────────────────────────────┘
```

#### 2. Recommendations Panel
```
┌─────────────────────────────────┐
│ 🤖 AI Recommendations (2)     × │
├─────────────────────────────────┤
│                                 │
│ 🟡 HIGH: MISSING_MODIFIER       │
│ Add modifier 25                 │
│ Expected: $150.00               │
│ Confidence: 85%                 │
│                                 │
│ 🔵 MEDIUM: PATIENT_BALANCE_DUE  │
│ Send patient statement          │
│ Expected: $313.00               │
│ Confidence: 90%                 │
│                                 │
│ [📊 View Dashboard] [✓ Apply]   │
└─────────────────────────────────┘
```

#### 3. Dashboard
```
┌──────────────────────────────────────┐
│  🤖 AI Claims Agent Dashboard        │
├──────────────────────────────────────┤
│  📋 100    💡 85    💰 $45K    ✅ 78% │
│  Claims    Recs    Recovery   Accept │
├──────────────────────────────────────┤
│  📊 Recent Recommendations           │
│  ┌────────────────────────────────┐  │
│  │ #6638786 - MISSING_MODIFIER    │  │
│  │ EYEMED | Expected: $150.00     │  │
│  └────────────────────────────────┘  │
│  ┌────────────────────────────────┐  │
│  │ #6638691 - PATIENT_BALANCE_DUE │  │
│  │ DAVIS | Expected: $313.00      │  │
│  └────────────────────────────────┘  │
└──────────────────────────────────────┘
```

---

## 🐛 **Troubleshooting:**

### Issue 1: Extension Not Loading

**Error:** "Manifest file is missing or unreadable"

**Solution:**
1. Make sure you selected the `chrome-extension` folder (not a subfolder)
2. Verify `manifest.json` exists in the folder
3. Check manifest.json has valid JSON syntax

### Issue 2: Button Not Appearing

**Possible causes:**
1. **Not on claim detail page** - Navigate to a specific claim
2. **Page not fully loaded** - Wait a few seconds, refresh page
3. **Selector mismatch** - Eyefinity HTML structure changed

**Debug:**
1. Right-click → Inspect
2. Open Console tab
3. Look for message: "🤖 AI Claims Assistant loaded"
4. If missing, check permissions

### Issue 3: ML Service Connection Failed

**Error:** "ML service unavailable"

**Solution:**
1. Start ML service: `python ml_prediction_service.py`
2. Check it's running on port 5000
3. Test: Open `http://localhost:5000/health` in browser
4. Should return: `{"status": "healthy"}`

### Issue 4: No Recommendations Showing

**Causes:**
1. **Claim has no issues** - System correctly identified no problems!
2. **ML service not running** - Start the Python service
3. **Data extraction failed** - Check console for errors

**Debug:**
1. Open browser console (F12)
2. Click "Analyze with AI"
3. Look for logged claim data
4. Verify fields are populated

### Issue 5: Dashboard Shows No Data

**Cause:** Dashboard API not running or no analyses performed yet

**Solution:**
1. Analyze at least one claim using the extension
2. Or load sample data in dashboard (automatically loads on first visit)

---

## 📝 **Extension Files Checklist:**

```
chrome-extension/
├── manifest.json          ✅ Extension configuration
├── content.js             ✅ Injects button, extracts data
├── content.css            ✅ Styles for injected UI
├── popup.html             ✅ Extension popup UI
├── popup.js               ✅ Popup functionality
├── background.js          ✅ Background service worker
└── icons/
    ├── icon16.png         ⚠️  Create these
    ├── icon48.png         ⚠️  Create these
    └── icon128.png        ⚠️  Create these
```

---

## 🎓 **Usage Workflow:**

### Daily Routine:

1. **Morning:** Start ML service
   ```bash
   python ml_prediction_service.py
   ```

2. **Open Eyefinity** in Chrome

3. **Navigate to claims** needing review

4. **Click "Analyze with AI"** on each claim

5. **Review recommendations** in the panel

6. **Apply fixes** or note for manual review

7. **Check dashboard** at end of day for summary

### Weekly Review:

1. Open dashboard
2. Filter by issue type
3. Identify patterns
4. Update business rules
5. Refine ML models based on outcomes

---

## 🔄 **Updating the Extension:**

When you make changes to extension files:

1. Go to `chrome://extensions/`
2. Click the **🔄 reload** icon under "AI Claims Assistant"
3. Refresh any Eyefinity tabs

No need to remove and re-add!

---

## 🎯 **Success Metrics:**

Track these in the dashboard:

- **Claims Analyzed:** How many claims reviewed
- **Recommendations Generated:** Issues detected
- **Acceptance Rate:** % of recommendations applied
- **Potential Recovery:** Total dollar amount identified
- **Time Saved:** Manual review time eliminated

---

## 🆘 **Getting Help:**

**Console Logs:**
```javascript
// In Eyefinity page, press F12, then:
console.log('Debug info');
```

**Common Errors:**
- `Uncaught TypeError` = JavaScript error in extension
- `Failed to fetch` = ML service not running
- `Element not found` = Selector mismatch with Eyefinity

**Reset Extension:**
1. Remove extension
2. Clear browser cache
3. Reload unpacked extension

---

## ✅ **Installation Complete!**

You now have:
- ✅ Dashboard showing real-time analytics
- ✅ Chrome extension adding AI to Eyefinity
- ✅ Automated claim analysis workflow

**Test it out on a real claim and see the magic happen!** 🚀

---

## 📞 **Support:**

- **Technical Issues:** Check console logs (F12)
- **ML Problems:** Verify service is running
- **UI Issues:** Check element selectors match Eyefinity version

---

**Ready to analyze claims with AI!** 🤖💡
