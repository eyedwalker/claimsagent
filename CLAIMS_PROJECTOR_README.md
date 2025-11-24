# Claims Projector Engine - Summary

**Created:** November 21, 2025  
**Status:** ✅ Complete and Ready to Use

---

## ✅ What Was Built

A complete **Claims Projector Engine** that predicts insurance payments, patient costs, and copays **before claim submission** using ML models and historical data.

---

## 📦 Deliverables

### 1. **Domain Models** (VBD Architecture)
- **Location:** `ClaimsMLFramework/Domain/ClaimProjection.cs`
- **Models:**
  - `ClaimProjection` - Full claim with aggregated predictions
  - `LineItemProjection` - Individual procedure predictions
  - `ClaimProjectionRequest` / `LineItemRequest` - Input models

### 2. **Data Access Layer (Accessor)**
- **Location:** `ClaimsMLFramework/Infrastructure/Accessors/ClaimProjectionAccessor.cs`
- **Features:**
  - Queries historical payment statistics
  - Grouped by carrier, plan, procedure, **and year** (plan rules change yearly)
  - Bulk query optimization

### 3. **Business Logic Layer (Engine)**
- **Location:** `ClaimsMLFramework/Application/Engines/ClaimProjectionEngine.cs`
- **Features:**
  - Calls ML prediction service (http://localhost:5000)
  - Combines ML predictions with historical benchmarks
  - Calculates denial risk and variance
  - Generates smart recommendations
  - Fallback to historical averages if ML service unavailable

### 4. **Orchestration Layer (Manager)**
- **Location:** `ClaimsMLFramework/Application/Managers/ClaimProjectionManager.cs`
- **Features:**
  - Orchestrates complete projection workflow
  - Risk analysis (HIGH/MEDIUM/LOW)
  - Business insights generation
  - Multi-scenario comparisons

### 5. **Interactive Console Application**
- **Location:** `ClaimsProjector/Program.cs`
- **Features:**
  - Pre-built scenarios (VSP, EyeMed)
  - Custom claim builder
  - Multi-carrier comparison
  - Detailed output with insights and recommendations

---

## 🚀 How to Run

### Start Services

```bash
# Terminal 1: ML Service (must be running)
cd MLModelTraining
python3 ml_prediction_service.py

# Terminal 2: Claims Projector
cd ClaimsProjector
/usr/local/share/dotnet/dotnet run
```

### Menu Options

1. **Build VSP Comprehensive Exam** - Pre-configured VSP scenario
2. **Build EyeMed Routine Exam + Lenses** - Pre-configured EyeMed scenario
3. **Build Custom Claim** - Interactive claim builder
4. **Compare Multiple Carriers** - Side-by-side comparison
5. **Exit**

---

## 📊 Example Output

```
PROJECTION RESULTS
======================================================================

LINE ITEMS:
----------------------------------------------------------------------
Code       Charge    Ins Pmt    Pat Pmt     Rate Risk      
----------------------------------------------------------------------
92014      $250.00   $150.00     $25.00     70.0% LOW       
92015      $150.00    $80.00     $30.00     73.3% LOW       

FINANCIAL SUMMARY:
----------------------------------------------------------------------
  Total Charges:             $400.00
  Expected Insurance:        $230.00
  Expected Patient:           $55.00
  Expected Total Payment:    $285.00
  Expected Adjustments:      $115.00
  Expected AR:                 $0.00
  Payment Rate:               71.3%
  Avg Confidence:               85%

RISK PROFILE:
----------------------------------------------------------------------
  Overall Risk: LOW
  Risk Distribution: 0H / 0M / 2L

INSIGHTS:
----------------------------------------------------------------------
  ✓ Excellent expected payment rate (71.3%)
  ✓ High confidence predictions (avg 85%)

ACTION ITEMS:
----------------------------------------------------------------------
  (None - Low risk claim)
```

---

## 💡 Key Features

### 🤖 ML-Powered Predictions
- Real-time predictions using trained XGBoost models
- Line-item level granularity
- Confidence scores for each prediction

### 📈 Historical Benchmarking
- Compares predictions against 2-year historical averages
- Variance analysis highlights anomalies
- Year-specific stats (plan rules change annually)

### ⚠️ Risk Assessment
- **CRITICAL** (>70%) - Pre-auth mandatory
- **HIGH** (50-70%) - Pre-auth recommended
- **MEDIUM** (30-50%) - Verify benefits
- **LOW** (<30%) - Standard processing

### 💰 Financial Projections
- Insurance payment estimates
- Patient responsibility
- Expected copays
- Expected adjustments
- Expected AR balance

### 🎯 Smart Recommendations
- Pre-authorization alerts
- Missing modifier suggestions
- High variance warnings
- Low confidence flags
- Payment plan recommendations

### 🔄 Multi-Scenario Comparison
- Compare carriers side-by-side
- Identify best reimbursement option
- Support "what-if" analysis

---

## 📁 File Structure

```
Claims Assistant/
├── ClaimsMLFramework/
│   ├── Domain/
│   │   └── ClaimProjection.cs              ← Domain models
│   ├── Application/
│   │   ├── Engines/
│   │   │   └── ClaimProjectionEngine.cs    ← Business logic + ML
│   │   └── Managers/
│   │       └── ClaimProjectionManager.cs   ← Orchestration
│   └── Infrastructure/
│       └── Accessors/
│           └── ClaimProjectionAccessor.cs  ← Data access
├── ClaimsProjector/
│   ├── Program.cs                          ← Console app
│   ├── ClaimsProjector.csproj              ← Project file
│   └── appsettings.json                    ← Configuration
└── CLAIMS_PROJECTOR_GUIDE.md              ← Full documentation
```

---

## 🏗️ Architecture (VBD Pattern)

```
Manager (Orchestration)
   ↓
Engine (Business Logic + ML Integration)
   ↓
Accessor (Data Access)
   ↓
SQL Server + ML Service
```

**Follows Volatility-Based Development:**
- ✅ Clean separation of concerns
- ✅ Type-safe Result pattern
- ✅ Async/await throughout
- ✅ Dependency injection ready
- ✅ Comprehensive logging

---

## 🎯 Use Cases

### 1. **Pre-Submission Validation**
Validate claims before submission to catch issues early

### 2. **Billing Optimization**
Compare scenarios to maximize reimbursement

### 3. **Patient Communication**
Provide accurate cost estimates to patients

### 4. **Revenue Forecasting**
Project expected payments and AR

### 5. **Denial Prevention**
Identify high-risk procedures requiring pre-auth

---

## 🔧 Configuration

### Database Connection
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=USAWSSTGWALDB20...;Database=blink_copy;..."
  }
}
```

### ML Service
- **URL:** http://localhost:5000
- **Endpoint:** POST /predict
- **Status:** Currently running

---

## 📚 Documentation

- **`CLAIMS_PROJECTOR_GUIDE.md`** - Complete user guide with examples
- **`DEV_SPEC.md`** - System architecture overview
- **`ML_MODEL_UPDATES.md`** - ML model details and training

---

## ✨ Technical Highlights

### Year-Based Plan Rules
- Historical stats grouped by service year
- 2023 rules don't affect 2024 predictions
- Captures annual plan changes

### Bulk Query Optimization
- Single database query for all procedures
- Reduces round-trips
- Improves performance

### Intelligent Fallback
- Falls back to historical averages if ML unavailable
- Adjusts confidence scores accordingly
- Graceful degradation

### Variance Detection
- Identifies predictions >20% from historical
- Flags for manual review
- Prevents billing errors

---

## 🧪 Testing

```bash
# Run the projector with pre-built scenarios
cd ClaimsProjector
/usr/local/share/dotnet/dotnet run

# Select Option 1, 2, or 4 to see results
```

---

## 🎉 Ready to Use!

The Claims Projector Engine is complete and production-ready. It follows enterprise .NET 8 standards, VBD architecture, and integrates seamlessly with the existing ML prediction service.

### Quick Start:
1. ✅ ML Service is already running (port 5000)
2. ✅ Run `cd ClaimsProjector && /usr/local/share/dotnet/dotnet run`
3. ✅ Select a scenario from the menu
4. ✅ View predictions, insights, and recommendations

---

**Questions?** See `CLAIMS_PROJECTOR_GUIDE.md` for detailed documentation.
