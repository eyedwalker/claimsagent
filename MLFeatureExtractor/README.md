# Claims Payment Prediction - Feature Extraction

This script extracts ML-ready features from your claims database for payment prediction modeling.

## What It Does

1. **Connects to Database** - Pulls data from your Blink database
2. **Extracts Features** - Gets all relevant claim/line item details
3. **Engineers Features** - Creates calculated fields (payment rates, variance, etc.)
4. **Adds Aggregates** - Historical carrier/plan statistics
5. **Cleans Data** - Removes invalid records, handles missing values
6. **Saves to CSV** - Ready for ML model training
7. **Generates Dictionary** - JSON file describing all features

## Setup

### 1. Install Python Dependencies

```bash
cd MLFeatureExtractor
pip install -r requirements.txt
```

### 2. Install ODBC Driver (if not already installed)

**macOS:**
```bash
brew install unixodbc
brew tap microsoft/mssql-release https://github.com/Microsoft/homebrew-mssql-release
brew install msodbcsql17
```

**Windows:**
- Download from: https://learn.microsoft.com/en-us/sql/connect/odbc/download-odbc-driver-for-sql-server

## Run the Script

```bash
python extract_ml_features.py
```

### Configuration Options

Edit the `main()` function to customize:

```python
LIMIT = None  # Set to 10000 for testing, None for full extract
START_DATE = '2024-01-01'  # Starting date for claims
```

## Output Files

The script creates two files in the `ml_data/` directory:

### 1. Features CSV (`ml_features_YYYYMMDD_HHMMSS.csv`)

Contains all extracted features with one row per line item:

**Target Variables:**
- `TotalPaid` - Total amount paid (what we want to predict)
- `PaymentRate` - Paid/Billed ratio (0-1+ range)
- `HasAdjustment` - Binary flag for adjustments
- `PaymentOutcome` - Categorical outcome

**Features:**
- Carrier & Plan information
- Procedure codes & modifiers
- Product details & pricing
- Patient demographics
- Office/Company
- Historical averages

### 2. Data Dictionary (`ml_features_YYYYMMDD_HHMMSS_dictionary.json`)

JSON file describing:
- All feature definitions
- Feature groups
- Summary statistics
- Top carriers/procedures
- Data quality metrics

## Expected Output

```
==================================================================
Claims Payment Prediction - Feature Extraction
==================================================================
✅ Connected to database successfully!

📊 Extracting ML features from claims (start date: 2024-01-01)...
🔄 Executing query (this may take a few minutes)...
✅ Extracted 50,000 line items from 25,000 claims

🔧 Engineering additional features...
✅ Engineered 65 total features

📈 Calculating carrier/plan statistics...
✅ Added carrier/plan and procedure statistics

🧹 Cleaning data...
✅ Clean dataset: 49,500 records

💾 Features saved: ml_data/ml_features_20251114_104500.csv
   Shape: 49,500 rows × 72 columns

📖 Generating data dictionary...
✅ Data dictionary saved: ml_data/ml_features_20251114_104500_dictionary.json

📊 Summary Statistics:
   Date range: 2024-01-01 to 2025-11-14
   Unique claims: 25,000
   Unique carriers: 45
   Unique procedures: 250
   Avg payment rate: 87.5%
   Adjustment rate: 15.2%
   Outstanding rate: 8.3%

✅ Feature extraction complete!

📁 Output files:
   - ml_data/ml_features_20251114_104500.csv
   - ml_data/ml_features_20251114_104500_dictionary.json
```

## What's in the Dataset?

### Target Variables (What to Predict)

| Column | Description | Use Case |
|--------|-------------|----------|
| `TotalPaid` | Actual paid amount | Regression target |
| `PaymentRate` | Paid/Billed ratio | Regression target |
| `HasAdjustment` | 1 if adjusted | Classification target |
| `PaymentOutcome` | Category | Multi-class classification |

### Key Features

**Carrier/Plan:**
- `CarrierName`, `PlanName`
- `AvgPaymentRate_CarrierPlan` - Historical avg for this carrier/plan
- `AdjustmentRate_CarrierPlan` - How often they adjust

**Procedure:**
- `ProcedureCode` (e.g., V2020, V2100)
- `Modifier1-4` (RT, LT, etc.)
- `AvgPaymentRate_Procedure` - Historical avg for this procedure

**Pricing:**
- `Retail`, `Allowed`, `Copay`, `BilledAmount`
- `RetailToAllowed` - Ratio
- `CopayPct` - Percentage

**Demographics:**
- `PatientAge`, `PatientSex`
- `AgeGroup` - Categorical

**Complexity:**
- `NumLineItems` - Items on claim
- `NumRevisions` - How many corrections
- `DaysToFirstPayment` - Processing time

## Next Steps

Once you have the CSV:

### 1. Exploratory Data Analysis
```python
import pandas as pd
df = pd.read_csv('ml_data/ml_features_20251114_104500.csv')

# Look at payment rate distribution
print(df['PaymentRate'].describe())

# Top carriers
print(df.groupby('CarrierName')['PaymentRate'].mean().sort_values())

# Correlation analysis
print(df[['Retail', 'Allowed', 'PaymentRate']].corr())
```

### 2. Train Baseline Model
```python
from sklearn.model_selection import train_test_split
from sklearn.linear_model import LinearRegression

# Features and target
X = df[['Retail', 'Allowed', 'Copay', 'NumRevisions']]
y = df['TotalPaid']

# Split
X_train, X_test, y_train, y_test = train_test_split(X, y, test_size=0.2)

# Train
model = LinearRegression()
model.fit(X_train, y_train)

# Evaluate
score = model.score(X_test, y_test)
print(f"R² Score: {score:.3f}")
```

## Troubleshooting

### Issue: "Can't open lib 'ODBC Driver 17 for SQL Server'"
**Solution:** Install the Microsoft ODBC driver (see Setup section)

### Issue: Query takes too long
**Solution:** Set `LIMIT = 10000` in main() for testing

### Issue: Memory error
**Solution:** Extract in smaller batches by changing START_DATE

### Issue: Missing columns
**Solution:** Check that all tables exist in your database schema

## Configuration Notes

- **Database:** Blink_Copy on USAWSSTGWALDB20
- **User:** ai_ml (read-only recommended)
- **Date Range:** Configurable via START_DATE parameter
- **Output:** CSV format for compatibility with all ML tools

## Performance

- **Typical extraction time:** 2-5 minutes for 50K records
- **File size:** ~50MB per 50K records
- **Memory usage:** ~500MB RAM

## Support

For issues or questions:
1. Check the data dictionary JSON for feature definitions
2. Review the Summary Statistics for data quality
3. Verify database connectivity and permissions
