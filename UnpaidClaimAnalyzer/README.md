# Unpaid Claim Analyzer - Phase 1

AI-powered analysis tool to identify unpaid/partial claims, predict expected payments, and prioritize corrections.

## Features

- **Database Query**: Identifies claims with outstanding AR older than configurable threshold
- **ML Predictions**: Predicts expected insurance and patient payments using trained XGBoost models
- **Discrepancy Detection**: Compares actual vs predicted payments to identify gaps
- **Issue Classification**: Categorizes issues (Missing Modifier, Denied, Underpayment, etc.)
- **Correctability Scoring**: Ranks claims by likelihood of successful correction (0-100%)
- **Detailed Reports**: CSV exports and summary reports for review

## Architecture

```
┌─────────────────┐
│  Database       │──┐
│  (SQL Server)   │  │
└─────────────────┘  │
                     ▼
             ┌───────────────────┐
             │ UnpaidClaimDetector│
             └─────────┬─────────┘
                       │
                       ▼
             ┌───────────────────┐       ┌─────────────────┐
             │ ClaimPredictorService│────►│ Python ML Service│
             └─────────┬─────────┘       └─────────────────┘
                       │                   (Flask API + Models)
                       ▼
             ┌───────────────────┐
             │ DiscrepancyAnalyzer│
             └─────────┬─────────┘
                       │
                       ▼
                  CSV Reports
```

## Prerequisites

1. **.NET 9 SDK** (or later)
2. **Python 3.9+** with packages: `flask`, `pandas`, `scikit-learn`, `xgboost`
3. **Trained ML models** (from MLModelTraining project)
4. **Database access** to blink_copy

## Configuration

Edit `appsettings.json`:

```json
{
  "ConnectionStrings": {
    "BillingDb": "Server=...;Database=blink_copy;..."
  },
  "AnalysisSettings": {
    "MinimumOutstandingAR": 10.00,
    "MinimumAgeDays": 30,
    "MaxClaimsToAnalyze": 1000,
    "ConfidenceThreshold": 0.70,
    "OutputDirectory": "./analysis_output",
    "PythonServiceUrl": "http://localhost:5000"
  }
}
```

## Usage

### Option 1: With ML Service (Recommended)

**Step 1**: Start Python ML prediction service

```bash
cd ../MLModelTraining
python ml_prediction_service.py
```

**Step 2**: Run the analyzer

```bash
dotnet run
```

### Option 2: Without ML Service (Fallback)

```bash
dotnet run
```

The analyzer will automatically fall back to historical averages if the ML service is unavailable.

## Output Files

The analyzer creates files in `./analysis_output/`:

1. **unpaid_claims_[timestamp].csv**
   - All unpaid claims found
   - Columns: ClaimId, CarrierName, ProcedureCode, OutstandingAR, etc.

2. **claim_discrepancies_[timestamp].csv**
   - Claims with payment gaps
   - Columns: ClaimId, ActualPayment, PredictedPayment, Gap, IssueType, CorrectabilityScore
   - Sorted by correctability score (highest first)

3. **analysis_summary_[timestamp].txt**
   - Executive summary with statistics
   - Top 20 high-priority claims for review
   - Issue type breakdown
   - Carrier AR breakdown

## Issue Types

The analyzer classifies issues into categories:

| Issue Type | Description | Suggested Action |
|------------|-------------|------------------|
| **MISSING_MODIFIER** | No payment, procedure may need modifier | Review carrier rules for modifiers |
| **CLAIM_DENIED** | Claim was denied by carrier | Review denial reason, correct, resubmit |
| **TIMELY_FILING** | Claim is >90 days old with no payment | Check timely filing limits |
| **UNDERPAYMENT** | Paid less than 50% of expected | Appeal with carrier |
| **PATIENT_BALANCE_DUE** | Insurance paid, patient balance remains | Send patient statement |
| **INCORRECT_ADJUSTMENT** | Has adjustments, payment mismatch | Review adjustment codes |
| **PAYMENT_PENDING** | General follow-up needed | Contact carrier for status |

## Correctability Score

Each claim receives a score (0-100%) indicating likelihood of successful correction:

- **80-100% (High Priority)** 🔴
  - Recent claims (<60 days)
  - Clear issue pattern
  - Good historical data
  - High confidence ML prediction

- **50-80% (Medium Priority)** 🟡
  - Moderate age (60-90 days)
  - Some complexity
  - Partial data available

- **0-50% (Low Priority)** ⚪
  - Old claims (>120 days)
  - Multiple revisions
  - Complex issues
  - Low ML confidence

## Example Output

```
╔══════════════════════════════════════════════════════════════╗
║         UNPAID CLAIM ANALYZER - Phase 1                     ║
╚══════════════════════════════════════════════════════════════╝

[1/5] Configuration Loaded
      Min AR: $10.00 | Min Age: 30 days | Max Claims: 1,000

[2/5] Querying unpaid claims from database...
      ✓ Found 847 unpaid/partial claims
      ✓ Total Outstanding AR: $127,456.89

[3/5] Running ML predictions...
      ✓ Generated 847 predictions

[4/5] Analyzing payment discrepancies...
      ✓ Identified 623 claims with significant discrepancies
      ✓ Potential recovery: $98,234.50

[5/5] Generating analysis summary...

═══════════════════════════════════════════════════════════════
  Analysis Date: 2025-11-15 09:15:00
═══════════════════════════════════════════════════════════════

  Total Claims Analyzed:            847
  Claims with Discrepancies:        623
  Total Outstanding AR:       $127,456.89
  Potential Recovery:          $98,234.50

  Priority Breakdown:
    🔴 High   (>80% fixable):       234
    🟡 Medium (50-80%):             289
    ⚪ Low    (<50%):               100

  Top Issue Types:
    - CLAIM_DENIED                   187 claims
    - MISSING_MODIFIER               145 claims
    - UNDERPAYMENT                    98 claims
    - PAYMENT_PENDING                 76 claims
    - TIMELY_FILING                   67 claims

  Top Carriers by AR:
    - VSP                        $45,678.90
    - EyeMed                     $32,456.12
    - Blue Cross                 $18,234.67
```

## Next Steps

After running the analyzer:

1. **Review high-priority claims** in `claim_discrepancies_*.csv`
2. **Start with top 20** from the summary report
3. **Manual verification** of suggested actions
4. **Track outcomes** to improve ML models
5. **Build AI Agent UI** for streamlined review (Phase 3)

## Troubleshooting

**Issue**: Python ML service connection error

**Solution**: 
- Ensure Flask service is running: `python ml_prediction_service.py`
- Check URL in appsettings.json matches service port
- Analyzer will fall back to historical averages

**Issue**: SQL connection timeout

**Solution**:
- Increase `CommandTimeoutSeconds` in appsettings.json
- Reduce `MaxClaimsToAnalyze`
- Check database connectivity

**Issue**: No claims found

**Solution**:
- Lower `MinimumOutstandingAR` threshold
- Reduce `MinimumAgeDays`
- Check claim status filters in SQL query

## Development

Built with:
- **.NET 9** - Console application
- **Dapper** - Lightweight ORM
- **Microsoft.Data.SqlClient** - Database access
- **Flask** - Python ML service
- **XGBoost** - ML models

## License

Internal use only - VSP Claims Processing
