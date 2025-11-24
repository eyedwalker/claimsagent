# 🚀 Quick Start - 5 Minutes to ML Pricing

## Step 1: Start Services (2 minutes)

Open **two terminals**:

### Terminal 1 - ML Service
```bash
cd "/Users/daviwa2@vsp.com/Claims Assistant/MLModelTraining"
python3 ml_prediction_service.py 5001
```

Wait for: `✅ ML Prediction Service running on port 5001`

### Terminal 2 - Dashboard API
```bash
cd "/Users/daviwa2@vsp.com/Claims Assistant/ClaimsMLDashboard"
dotnet run
```

Wait for: `Now listening on: http://localhost:5033`

---

## Step 2: Install Extension (1 minute)

1. Open Chrome
2. Go to `chrome://extensions/`
3. Toggle **Developer mode** ON (top-right)
4. Click **Load unpacked**
5. Select folder: `/Users/daviwa2@vsp.com/Claims Assistant/BrowserExtension`
6. Done! 🎉

---

## Step 3: Test It (2 minutes)

1. Navigate to Eyefinity order page:
   ```
   https://pm-ci.eyefinity.com/EPM/Patient/EyeglassOrder?Id=7190114
   ```

2. Wait ~2 seconds

3. See the pricing overlay slide in from the right! 💰

---

## What You'll See

```
╔═══════════════════════════════════╗
║   🤖 ML Pricing Assistant         ║
╠═══════════════════════════════════╣
║ Insurance Payment:  $368.50       ║
║ Patient Payment:    $45.20        ║
║ Total Expected:     $413.70       ║
╠═══════════════════════════════════╣
║ Carrier:    VSP                   ║
║ Plan:       VSP CHOICE            ║
║ Confidence: ████████░░ 78%        ║
║ Codes:      V2020, V2781, V2750   ║
╚═══════════════════════════════════╝
```

---

## Troubleshooting

### "Overlay not appearing"
- Press F12 and check Console for errors
- Verify both services are running (check terminals)
- Refresh the Eyefinity page

### "CORS error"
- Dashboard must be running
- Check `http://localhost:5033` is accessible

### "API error"
- ML service must be running
- Check `http://localhost:5001/api/health` returns healthy

---

## You're Done! 🎉

The extension will now:
- ✅ Extract order data automatically
- ✅ Get ML predictions in real-time
- ✅ Show pricing with confidence scores
- ✅ Update when you change the order

For detailed docs, see:
- `BROWSER_EXTENSION_SETUP.md` - Full setup guide
- `README.md` - Extension documentation
- `../BROWSER_EXTENSION_COMPLETE.md` - Complete overview
