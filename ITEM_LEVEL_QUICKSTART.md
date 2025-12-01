# 🚀 Item-Level Predictions - Quick Start

## What This Does

Enables you to predict **individual item pricing** (Frame, Lens, Coatings) instead of just total claim amounts.

**Result:** Match the exact breakdown shown in your Eyefinity order summary!

---

## ✅ Pre-Flight Checklist

Before starting, ensure you have:

- [ ] Python 3.8+ installed
- [ ] Access to `blink_copy` database on USAWSSTGWALDB20
- [ ] Credentials: `ai_ml` / `Eyefinity@2025`
- [ ] 10-20 GB free disk space (for training data)
- [ ] 2-4 hours for full process

---

## 📋 Execution Checklist

### Phase 1: Extract Training Data (30-60 minutes)

```bash
cd MLFeatureExtractor

# Install dependencies
pip install pandas sqlalchemy pymssql numpy

# Run extraction
python extract_item_level_features.py
```

**✅ Success Indicators:**
- Outputs: `ml_data_item_level/item_level_features_*.csv`
- File size: 100-500 MB
- Row count: 50,000+ items
- Item types: Frame, LensBase, Coating, etc.

**⚠️ If it fails:**
- Check database connection
- Verify `InvoiceInsuranceDet` table exists
- Reduce `LIMIT` to 10000 for testing

---

### Phase 2: Train ML Models (30-90 minutes)

```bash
cd ../MLModelTraining

# Install dependencies
pip install scikit-learn xgboost

# Run training
python train_item_level_models.py
```

**✅ Success Indicators:**
- Creates `models/item_level/` directory
- 15+ `.pkl` files created
- R² scores > 0.80 for most item types
- Training completes without errors

**Expected Performance:**
```
Frame_Insurance:      R² = 0.88-0.92  (Excellent)
LensBase_Insurance:   R² = 0.90-0.95  (Excellent)
Coating_Insurance:    R² = 0.80-0.88  (Good)
```

**⚠️ If accuracy is low (<0.70):**
- Increase training data date range
- Add more historical data
- Check for data quality issues

---

### Phase 3: Start Prediction Service (2 minutes)

```bash
cd MLModelTraining

# Install Flask
pip install flask flask-cors

# Start service
python item_level_prediction_service.py
```

**✅ Success Indicators:**
- Server starts on `http://localhost:5001`
- Logs show "Service ready with X item-type models"
- Health check works: `curl http://localhost:5001/api/health`

**Keep this terminal running!**

---

### Phase 4: Test Predictions (5 minutes)

Open a new terminal and test:

```bash
curl -X POST http://localhost:5001/api/predict/items \
  -H "Content-Type: application/json" \
  -d '{
    "carrier": "VSP",
    "plan": "Choice",
    "patient_age": 45,
    "patient_sex": "M",
    "service_date": "2024-11-24",
    "items": [
      {
        "item_type": "Frame",
        "item_name": "AIRLOCK 2001",
        "retail_price": 249.95
      },
      {
        "item_type": "LensBase",
        "item_name": "Single Vision",
        "retail_price": 170.00
      },
      {
        "item_type": "Coating",
        "item_name": "Elite Uvr Ar",
        "retail_price": 145.00
      }
    ]
  }'
```

**✅ Expected Response:**
```json
{
  "predictions": [
    {
      "item_type": "Frame",
      "retail_price": 249.95,
      "predicted_insurance_benefit": 193.99,
      "predicted_patient_responsibility": 55.96,
      "confidence": 0.85
    },
    ...
  ],
  "summary": {
    "total_retail": 564.95,
    "total_insurance_benefit": 428.99,
    "total_patient_responsibility": 135.96
  }
}
```

---

## 🎯 Validation Checklist

Your implementation is successful if:

- [ ] API returns predictions for all item types
- [ ] Predictions sum correctly (insurance + patient ≈ retail)
- [ ] Confidence scores > 0.75
- [ ] Response time < 500ms per prediction
- [ ] Health check endpoint returns "healthy"

---

## 📊 Quick Performance Check

Run this to see model accuracy:

```bash
cat MLModelTraining/results/item_level/model_results.csv
```

**Target Metrics:**
| Model | Target MAE | Your Result |
|-------|-----------|-------------|
| Frame Insurance | < $15 | _____ |
| LensBase Insurance | < $10 | _____ |
| Coating Insurance | < $20 | _____ |
| Patient Responsibility | < $15 | _____ |

**MAE (Mean Absolute Error):** Average $ difference between prediction and actual

---

## 🔄 Retraining Schedule

**When to retrain:**
- [ ] Monthly (recommended)
- [ ] When accuracy drops below 0.80 R²
- [ ] After major carrier contract changes
- [ ] When adding new item types

**How to retrain:**
```bash
# 1. Extract latest data
cd MLFeatureExtractor
python extract_item_level_features.py

# 2. Retrain models
cd ../MLModelTraining
python train_item_level_models.py

# 3. Restart service
pkill -f item_level_prediction_service
python item_level_prediction_service.py
```

---

## 🆘 Troubleshooting

### Problem: Extraction fails with database error

**Solution:**
```bash
# Test database connection
python -c "
import pymssql
conn = pymssql.connect(
    server='USAWSSTGWALDB20.awsnonprod.local',
    user='ai_ml',
    password='Eyefinity@2025',
    database='blink_copy'
)
print('✓ Connected!')
"
```

### Problem: Models have low accuracy

**Solutions:**
1. Increase data: Change `START_DATE = '2023-01-01'` in extraction script
2. Check data quality: Review `item_level_features_*_summary.json`
3. Add features: Edit feature list in training script

### Problem: Prediction service won't start

**Check:**
```bash
# Verify all model files exist
ls -lh MLModelTraining/models/item_level/

# Should see:
# xgb_insurance_unified.pkl
# xgb_patient_unified.pkl
# label_encoders.pkl
# scaler.pkl
# feature_config.json
```

### Problem: Predictions don't match actual

**This is expected during initial training!**

- Unified models: 70-85% accurate
- Item-specific models: 80-95% accurate
- Improves with more training data

---

## 📁 File Locations

After completion, you should have:

```
Claims Assistant/
├── MLFeatureExtractor/
│   ├── extract_item_level_features.py  ← New script
│   └── ml_data_item_level/            ← Training data
│       ├── item_level_features_*.csv
│       ├── item_type_stats_*.csv
│       └── *_summary.json
│
├── MLModelTraining/
│   ├── train_item_level_models.py     ← New script
│   ├── item_level_prediction_service.py ← New API
│   ├── models/item_level/             ← Trained models
│   │   ├── xgb_insurance_*.pkl
│   │   ├── xgb_patient_*.pkl
│   │   ├── label_encoders.pkl
│   │   ├── scaler.pkl
│   │   └── feature_config.json
│   └── results/item_level/
│       ├── model_results.csv
│       └── training_summary.txt
│
└── ITEM_LEVEL_PREDICTION_GUIDE.md     ← Detailed guide
```

---

## 🎉 Success!

You now have working item-level predictions!

**Next Steps:**
1. Integrate with browser extension
2. Add to dashboard UI
3. Monitor accuracy over time
4. Retrain monthly with new data

**Questions?** Review `ITEM_LEVEL_PREDICTION_GUIDE.md` for detailed information.

---

## 📞 Quick Reference

**Service Endpoints:**
- Health: `GET http://localhost:5001/api/health`
- Predict: `POST http://localhost:5001/api/predict/items`
- Carriers: `GET http://localhost:5001/api/carriers`
- Item Types: `GET http://localhost:5001/api/item-types`

**Common Commands:**
```bash
# Check if service is running
curl http://localhost:5001/api/health

# Stop service
pkill -f item_level_prediction_service

# View logs
tail -f nohup.out  # if running as daemon

# Check model performance
cat MLModelTraining/results/item_level/model_results.csv
```

**Ready to go!** Start with Phase 1 extraction. 🚀
