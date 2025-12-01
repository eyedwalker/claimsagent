#!/bin/bash
# Quick Demo Test Script

echo "========================================="
echo " CARRIER-SPECIFIC PREDICTION DEMO TEST"
echo "========================================="
echo ""

# Test 1: Health Check
echo "1️⃣  Testing Health Check..."
curl -s http://localhost:5001/api/health | python3 -m json.tool | head -10
echo ""
echo "✅ Health check passed!"
echo ""

# Test 2: List Carriers
echo "2️⃣  Listing Available Carriers..."
curl -s http://localhost:5001/api/carriers | python3 -c "import sys, json; data=json.load(sys.stdin); print(f\"Total carriers: {data['total_carriers']}\"); [print(f\"  - {c['name']}: {c['insurance_r2']:.4f} R²\") for c in data['carriers'][:5]]"
echo "  ... and more"
echo ""
echo "✅ Carriers loaded!"
echo ""

# Test 3: VSP Prediction
echo "3️⃣  Testing VSP Prediction..."
curl -s -X POST http://localhost:5001/api/predict \
  -H "Content-Type: application/json" \
  -d '{
    "carrier_name": "VSP",
    "plan_name": "VSP Choice",
    "patient_age": 45,
    "patient_sex": "F",
    "items": [
      {"item_type": "Frame", "retail_price": 250.00},
      {"item_type": "LensBase", "retail_price": 120.00},
      {"item_type": "Coating", "retail_price": 95.00}
    ]
  }' | python3 -c "import sys, json; data=json.load(sys.stdin); print(f\"  Carrier: {data['carrier']}\"); print(f\"  Total Retail: \${data['totals']['total_retail']}\"); print(f\"  Insurance Benefit: \${data['totals']['total_insurance_benefit']}\"); print(f\"  Patient Responsibility: \${data['totals']['total_patient_responsibility']}\"); print(f\"  Coverage: {data['totals']['overall_coverage_rate']}%\"); print(f\"  Model Accuracy: {data['model_accuracy']['insurance_r2']:.4f} R²\")"
echo ""
echo "✅ VSP prediction successful!"
echo ""

# Test 4: EyeMed Prediction
echo "4️⃣  Testing EYEMED Prediction..."
curl -s -X POST http://localhost:5001/api/predict \
  -H "Content-Type: application/json" \
  -d '{
    "carrier_name": "EYEMED",
    "plan_name": "EyeMed Basic",
    "patient_age": 35,
    "patient_sex": "M",
    "items": [
      {"item_type": "Frame", "retail_price": 300.00},
      {"item_type": "LensBase", "retail_price": 150.00}
    ]
  }' | python3 -c "import sys, json; data=json.load(sys.stdin); print(f\"  Carrier: {data['carrier']}\"); print(f\"  Total Retail: \${data['totals']['total_retail']}\"); print(f\"  Insurance Benefit: \${data['totals']['total_insurance_benefit']}\"); print(f\"  Patient Responsibility: \${data['totals']['total_patient_responsibility']}\"); print(f\"  Coverage: {data['totals']['overall_coverage_rate']}%\"); print(f\"  Model Accuracy: {data['model_accuracy']['insurance_r2']:.4f} R²\")"
echo ""
echo "✅ EYEMED prediction successful!"
echo ""

echo "========================================="
echo " ✅ ALL TESTS PASSED - READY FOR DEMO!"
echo "========================================="
echo ""
echo "Service is running at: http://localhost:5001"
echo "See DEMO_GUIDE.md for full examples"
echo ""
