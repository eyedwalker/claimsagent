# ML Model Training - Claims Payment Prediction

Train machine learning models to predict insurance and patient payment amounts for claims line items.

## Dataset

- **327,404 line items** from 100,000 claims (last 6 months)
- **5,211 carrier/plan/procedure** historical statistics
- **40+ features** including demographics, timing, procedures, and historical payment rates

## Models Trained

### Insurance Payment Prediction
1. **Random Forest** - Ensemble of decision trees
2. **XGBoost** - Gradient boosted trees

### Patient Payment Prediction
1. **Random Forest** - Ensemble of decision trees
2. **XGBoost** - Gradient boosted trees

## Setup

```bash
# Install dependencies
pip install -r requirements.txt
```

## Usage

```bash
# Train all models
python train_payment_models.py
```

**Training time:** ~5-10 minutes on typical hardware

## Output

### Models (saved to `models/`)
- `rf_insurance.pkl` - Random Forest for insurance payments
- `xgb_insurance.pkl` - XGBoost for insurance payments
- `rf_patient.pkl` - Random Forest for patient payments
- `xgb_patient.pkl` - XGBoost for patient payments
- `label_encoders.pkl` - Categorical feature encoders
- `scaler.pkl` - Numerical feature scaler
- `feature_config.json` - Feature configuration

### Results (saved to `results/`)
- `model_results.csv` - Performance metrics (MAE, RMSE, R²)
- `training_summary.txt` - Detailed training summary

## Features Used

### Categorical
- CarrierName
- ProcedureCode
- PatientSex
- AgeGroup (0-18, 19-35, 36-50, 51-65, 66+)

### Numerical
- PatientAge
- ServiceDayOfWeek, ServiceMonth
- Historical statistics (avg payments, payment rate, std dev, adjustment rate)
- Timing flags (IsWeekend, IsQ4)
- HasAdjustment flag

## Evaluation Metrics

- **MAE** (Mean Absolute Error) - Average dollar error
- **RMSE** (Root Mean Squared Error) - Penalizes larger errors
- **R²** (R-squared) - Proportion of variance explained (0-1, higher is better)

## Next Steps

1. **Use trained models** - Load pickled models for predictions
2. **Evaluate by carrier** - Analyze performance per carrier
3. **Feature importance** - Understand which features matter most
4. **Hyperparameter tuning** - Optimize model parameters
5. **Deploy to production** - Create prediction API
