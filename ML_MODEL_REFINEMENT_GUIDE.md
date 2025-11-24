# ML Model Refinement Guide

## 🎯 Goal
Improve insurance and patient payment prediction models from current **64% R²** to **75-80% R²** for better claim correction recommendations.

---

## 📊 Current Model Performance

### Insurance Payment Prediction (Good ✅)
- **R² Score:** 0.638 (63.8% variance explained)
- **MAE:** $23.25 (average error)
- **RMSE:** $36.70
- **Model:** XGBoost with 15 features

### Patient Payment Prediction (Needs Improvement ⚠️)
- **R² Score:** -0.64 (negative = worse than baseline)
- **MAE:** $0.006  
- **Reason:** Most patient payments are $0 (sparse/imbalanced data)
- **Solution:** Classification + Regression approach needed

---

## 🔧 Refinement Strategies

### Strategy 1: Feature Engineering (High Impact 🚀)

#### Add Domain-Specific Features

**1. Carrier-Specific Features**
```python
# Add carrier payment behavior
df['CarrierAvgDenialRate'] = carrier_denial_stats
df['CarrierAvgProcessingDays'] = carrier_timing_stats
df['CarrierPreferredModifiers'] = carrier_modifier_patterns
```

**2. Temporal Features**
```python
# Seasonal effects
df['IsEndOfYear'] = df['ServiceMonth'].isin([11, 12])
df['IsQ1'] = df['ServiceMonth'].isin([1, 2, 3])
df['DaysSinceLastClaim'] = days_since_last_claim_for_patient
```

**3. Historical Success Features**
```python
# Office/provider patterns
df['OfficeSuccessRateForCarrier'] = office_carrier_success
df['ProviderAvgReimbursement'] = provider_payment_averages
df['OfficeTimeliness'] = avg_days_to_submit
```

**4. Claim Complexity Features**
```python
df['NumLineItems'] = line_item_count_per_claim
df['HasMultipleProcedures'] = (df['NumLineItems'] > 1).astype(int)
df['MixedProcedureTypes'] = has_different_procedure_categories
df['RequiresAuthorization'] = procedure_needs_auth
```

**5. Financial Context Features**
```python
df['ChargeToAllowanceRatio'] = df['ChargeAmount'] / df['AllowedAmount']
df['PatientResponsibilityRate'] = df['Copay'] / df['TotalCharge']
df['HistoricalPaymentVariance'] = std_dev_for_carrier_procedure
```

---

### Strategy 2: Better Patient Payment Model (Critical 🎯)

#### Two-Stage Approach

**Stage 1: Classification (Will Patient Pay?)**
```python
from sklearn.ensemble import RandomForestClassifier

# Binary classification
y_pat_binary = (df['FinalPatPayment'] > 0).astype(int)

clf = RandomForestClassifier(n_estimators=200, max_depth=10)
clf.fit(X_train, y_pat_binary)

# Features that matter for "will pay":
# - PatientAge, InsuranceType, Copay amount, Deductible status
```

**Stage 2: Regression (How Much?)**
```python
# Only for cases where payment expected
mask = y_pat_binary == 1
X_train_nonzero = X_train[mask]
y_train_nonzero = y_train[mask]

reg = XGBRegressor(n_estimators=200)
reg.fit(X_train_nonzero, y_train_nonzero)
```

**Combined Prediction:**
```python
def predict_patient_payment(X):
    will_pay_prob = clf.predict_proba(X)[:, 1]
    payment_amount = reg.predict(X)
    
    # Combine: probability * amount
    return will_pay_prob * payment_amount
```

---

### Strategy 3: Hyperparameter Tuning (Medium Impact 📈)

#### XGBoost Optimization

```python
from sklearn.model_selection import RandomizedSearchCV

param_distributions = {
    'n_estimators': [100, 200, 300, 500],
    'max_depth': [6, 8, 10, 12],
    'learning_rate': [0.01, 0.05, 0.1, 0.2],
    'subsample': [0.7, 0.8, 0.9, 1.0],
    'colsample_bytree': [0.7, 0.8, 0.9, 1.0],
    'min_child_weight': [1, 3, 5, 7],
    'gamma': [0, 0.1, 0.2, 0.3]
}

search = RandomizedSearchCV(
    XGBRegressor(),
    param_distributions,
    n_iter=50,
    cv=5,
    scoring='neg_mean_absolute_error',
    n_jobs=-1
)

search.fit(X_train, y_ins_train)
best_model = search.best_estimator_
```

#### Random Forest Tuning

```python
param_distributions = {
    'n_estimators': [100, 200, 300],
    'max_depth': [10, 15, 20, None],
    'min_samples_split': [5, 10, 20],
    'min_samples_leaf': [2, 5, 10],
    'max_features': ['sqrt', 'log2', 0.5]
}
```

---

### Strategy 4: Ensemble Methods (High Impact 🎖️)

#### Stacking Multiple Models

```python
from sklearn.ensemble import StackingRegressor
from sklearn.linear_model import Ridge

# Base models
xgb_model = XGBRegressor(n_estimators=200, max_depth=8)
rf_model = RandomForestRegressor(n_estimators=200, max_depth=15)
lgbm_model = LGBMRegressor(n_estimators=200, max_depth=8)

# Meta-model
stacking = StackingRegressor(
    estimators=[
        ('xgb', xgb_model),
        ('rf', rf_model),
        ('lgbm', lgbm_model)
    ],
    final_estimator=Ridge()
)

stacking.fit(X_train, y_train)
```

#### Weighted Averaging

```python
def weighted_ensemble_predict(X):
    xgb_pred = xgb_model.predict(X)
    rf_pred = rf_model.predict(X)
    
    # Weight by validation performance
    weights = [0.6, 0.4]  # Based on validation R²
    return weights[0] * xgb_pred + weights[1] * rf_pred
```

---

### Strategy 5: Data Quality Improvements (Foundation 🏗️)

#### Better Data Cleaning

**1. Outlier Handling**
```python
# Use IQR method instead of percentiles
Q1 = df['FinalInsPayment'].quantile(0.25)
Q3 = df['FinalInsPayment'].quantile(0.75)
IQR = Q3 - Q1
lower_bound = Q1 - 1.5 * IQR
upper_bound = Q3 + 1.5 * IQR

df = df[(df['FinalInsPayment'] >= lower_bound) & 
        (df['FinalInsPayment'] <= upper_bound)]
```

**2. Missing Value Imputation**
```python
from sklearn.impute import KNNImputer

# Use KNN instead of median/mean
imputer = KNNImputer(n_neighbors=5)
df[numerical_cols] = imputer.fit_transform(df[numerical_cols])
```

**3. Feature Scaling**
```python
from sklearn.preprocessing import RobustScaler

# RobustScaler is less sensitive to outliers
scaler = RobustScaler()
X_train_scaled = scaler.fit_transform(X_train)
```

---

### Strategy 6: Cross-Validation & Evaluation (Essential 📏)

#### Proper Validation Strategy

```python
from sklearn.model_selection import TimeSeriesSplit

# Use time-based split (don't predict past from future)
tscv = TimeSeriesSplit(n_splits=5)

for train_idx, val_idx in tscv.split(X):
    X_train_fold = X.iloc[train_idx]
    X_val_fold = X.iloc[val_idx]
    
    model.fit(X_train_fold, y_train_fold)
    val_predictions = model.predict(X_val_fold)
    
    # Evaluate
    print(f"Fold MAE: ${mean_absolute_error(y_val_fold, val_predictions):.2f}")
```

#### Better Metrics

```python
def evaluate_model(y_true, y_pred):
    mae = mean_absolute_error(y_true, y_pred)
    rmse = np.sqrt(mean_squared_error(y_true, y_pred))
    r2 = r2_score(y_true, y_pred)
    mape = np.mean(np.abs((y_true - y_pred) / y_true)) * 100
    
    # Binned accuracy (within $X)
    within_10 = np.mean(np.abs(y_true - y_pred) <= 10)
    within_20 = np.mean(np.abs(y_true - y_pred) <= 20)
    within_50 = np.mean(np.abs(y_true - y_pred) <= 50)
    
    return {
        'MAE': mae,
        'RMSE': rmse,
        'R2': r2,
        'MAPE': mape,
        'Within_$10': within_10,
        'Within_$20': within_20,
        'Within_$50': within_50
    }
```

---

## 🎯 Priority Action Plan

### Week 1: Quick Wins
1. **Add 10-15 new features** (carrier stats, temporal, complexity)
2. **Fix patient payment model** (two-stage approach)
3. **Basic hyperparameter tuning** (grid search top parameters)

**Expected Improvement:** R² from 0.64 → 0.70 (+6%)

### Week 2: Advanced Techniques
1. **Feature selection** (remove low-importance features)
2. **Ensemble stacking** (combine XGB + RF + LightGBM)
3. **Cross-validation** (proper time-series split)

**Expected Improvement:** R² from 0.70 → 0.75 (+5%)

### Week 3: Fine-Tuning
1. **Extensive hyperparameter search** (RandomizedSearchCV)
2. **Per-carrier models** (separate model for top 5 carriers)
3. **Uncertainty quantification** (prediction intervals)

**Expected Improvement:** R² from 0.75 → 0.78 (+3%)

---

## 📈 Feature Importance Analysis

### Current Top Features (Insurance Payment)

```python
import matplotlib.pyplot as plt

# Get feature importance
importance = model.feature_importances_
features = X_train.columns

# Plot
plt.barh(features, importance)
plt.xlabel('Importance')
plt.title('Feature Importance - Insurance Payment')
plt.tight_layout()
plt.savefig('feature_importance.png')
```

**Expected Important Features:**
1. HistoricalAvgPayment (carrier/procedure combo)
2. AllowedAmount
3. ProcedureCode  
4. CarrierName
5. ServiceMonth (timing)
6. PatientAge
7. HasPriorDenials

---

## 🔬 Experiments to Run

### Experiment 1: Carrier-Specific Models

```python
# Train separate model for each major carrier
top_carriers = ['VSP', 'EyeMed', 'UnitedHealthcare', 'Aetna', 'BCBS']

carrier_models = {}
for carrier in top_carriers:
    carrier_data = df[df['CarrierName'] == carrier]
    X_carrier = carrier_data[features]
    y_carrier = carrier_data['FinalInsPayment']
    
    model = XGBRegressor()
    model.fit(X_carrier, y_carrier)
    carrier_models[carrier] = model
```

### Experiment 2: Procedure Category Models

```python
# Group procedures by type
procedure_categories = {
    'Exam': ['92004', '92014', '92015'],
    'Testing': ['92083', '92225', '92250'],
    'Frames': ['V2020', 'V2025'],
    'Lenses': ['V2100', 'V2200']
}

category_models = {}
for category, procedures in procedure_categories.items():
    category_data = df[df['ProcedureCode'].isin(procedures)]
    # Train model...
```

### Experiment 3: Neural Network

```python
from tensorflow import keras

model = keras.Sequential([
    keras.layers.Dense(128, activation='relu', input_shape=(n_features,)),
    keras.layers.Dropout(0.3),
    keras.layers.Dense(64, activation='relu'),
    keras.layers.Dropout(0.3),
    keras.layers.Dense(32, activation='relu'),
    keras.layers.Dense(1)
])

model.compile(optimizer='adam', loss='mse', metrics=['mae'])
model.fit(X_train, y_train, epochs=100, batch_size=32, 
          validation_split=0.2, callbacks=[early_stopping])
```

---

## 📊 Tracking Improvements

### Create Experiment Log

```python
import mlflow

mlflow.start_run(run_name="xgb_v2_more_features")
mlflow.log_params({
    'n_estimators': 200,
    'max_depth': 10,
    'learning_rate': 0.1,
    'num_features': 25
})
mlflow.log_metrics({
    'mae': 20.5,
    'rmse': 32.1,
    'r2': 0.71
})
mlflow.end_run()
```

### Version Control Models

```
models/
├── v1_baseline/
│   ├── xgb_insurance.pkl (R²=0.64)
│   └── rf_insurance.pkl (R²=0.64)
├── v2_more_features/
│   ├── xgb_insurance.pkl (R²=0.70)
│   └── rf_insurance.pkl (R²=0.69)
└── v3_ensemble/
    └── stacked_insurance.pkl (R²=0.75)
```

---

## 🎯 Target Metrics

### Success Criteria

| Metric | Current | Target | Stretch |
|--------|---------|--------|---------|
| Insurance R² | 0.64 | 0.75 | 0.80 |
| Insurance MAE | $23 | $18 | $15 |
| Patient R² | -0.64 | 0.50 | 0.65 |
| Patient MAE | N/A | $5 | $3 |

### Business Impact

- **75% R²** = Reliable enough for automated recommendations
- **80% R²** = High confidence for automatic corrections
- **$18 MAE** = Average error under typical copay amount

---

## 🚀 Next Steps

1. **Run training script with new features**
```bash
cd MLModelTraining
python train_payment_models_v2.py
```

2. **Compare results**
```bash
python compare_model_versions.py --v1 models/v1 --v2 models/v2
```

3. **Deploy best model**
```bash
cp models/v2/xgb_insurance.pkl models/production/
```

4. **Update prediction service**
```bash
python ml_prediction_service.py --model-version v2
```

---

## 📚 Resources

- **XGBoost Tuning:** https://xgboost.readthedocs.io/en/stable/tutorials/param_tuning.html
- **Feature Engineering:** https://www.kaggle.com/learn/feature-engineering
- **Imbalanced Data:** https://imbalanced-learn.org/
- **Model Ensembles:** https://scikit-learn.org/stable/modules/ensemble.html

---

**Ready to start? Begin with Strategy 1 (Feature Engineering) for the biggest impact!** 🚀
