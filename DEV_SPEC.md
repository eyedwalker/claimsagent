# Claims Assistant - Developer Specification

**Version:** 1.0  
**Last Updated:** November 19, 2025  
**Status:** Production-Ready (Phase 1 Complete)

---

## 📋 Executive Summary

The **Claims Assistant** is an AI-powered claims processing system that analyzes healthcare claims, predicts payment outcomes, identifies discrepancies, and recommends corrections. The system integrates with Eyefinity Practice Management via browser automation and Chrome extension, providing real-time analysis and automated workflows.

### Key Capabilities
- **ML-Powered Payment Prediction** - Predict insurance and patient payments (75-85% R²)
- **Real-Time Analysis** - Browser extension analyzes claims in Eyefinity UI
- **Automated Recommendations** - AI suggestions with confidence scores
- **Interactive Dashboard** - Real-time monitoring and analytics
- **Batch Processing** - Extract/analyze 100K+ claims for training
- **VBD Architecture** - Enterprise .NET 8 framework

---

## 🏗️ System Architecture

```text
┌──────────────────────────────────────────────────────────┐
│  INTERFACES: Chrome Extension | Dashboard | CLI | Agent  │
└────────┬─────────────────────────┬─────────────┬─────────┘
         │                         │             │
         ▼                         ▼             ▼
┌────────────────────────┐  ┌─────────────────────────────┐
│  ML Service (Python)   │  │  ClaimsMLFramework (.NET)   │
│  - Flask :5000         │  │  - Managers → Engines →     │
│  - XGBoost/LightGBM    │  │    Accessors                │
└────────┬───────────────┘  └──────────┬──────────────────┘
         │                             │
         └──────────┬──────────────────┘
                    ▼
         ┌──────────────────────────────┐
         │  SQL Server (blink DB)       │
         │  1.17M claims, 4.86M services│
         └──────────────────────────────┘
```

### VBD Layers

**Managers** (orchestration) → **Engines** (business logic) → **Accessors** (data access) → **Database**

All operations return `Result<T>` for type-safe error handling.

---

## 💻 Technical Stack

### Backend

- **.NET:** 8, ASP.NET Core, C# 12, EF Core 8, Dapper, ML.NET, Serilog
- **Python:** Flask, XGBoost, LightGBM, scikit-learn, pandas

### Frontend

- **Web:** Blazor Interactive Server, Bootstrap 5
- **Extension:** Chrome Manifest V3, Vanilla JS
- **Automation:** Selenium WebDriver

### Infrastructure

- **Database:** SQL Server 2022 (USAWSSTGWALDB20)
- **CI/CD:** GitHub Actions, Azure DevOps compatible
- **Container:** Docker (mcr.microsoft.com/dotnet/aspnet:8.0)

---

## 🧩 Core Components

### 1. ClaimsMLFramework (.NET Library)

**Path:** `/ClaimsMLFramework/`

Enterprise framework for claims data access and ML operations.

**Key Classes:**

- **Domain:** `ClaimInfo`, `ClaimServiceInfo`, `Result<T>`
- **Accessors:** `BaseAccessor`, `ClaimInfoAccessor`, `ClaimServiceAccessor`
- **Engines:** `ClaimAnalysisEngine` (stats), `ClaimPredictionEngine` (ML.NET)
- **Managers:** `ClaimMLManager` (orchestration)

**Example:**

```csharp
var analysisEngine = new ClaimAnalysisEngine(claimAccessor, serviceAccessor, logger);
var result = await analysisEngine.AnalyzePaymentPatternsAsync(startDate, endDate);
```

---

### 2. ML Prediction Service (Python)

**Path:** `/MLModelTraining/`  
**Port:** 5000

Flask REST API for predictions.

**Endpoints:**

- `POST /predict` - Predict insurance/patient payments
- `GET /health` - Service health check

**Request:**

```json
{
  "carrier": "EYEMED",
  "procedure_code": "92014",
  "charge_amount": 250.0,
  "patient_age": 45
}
```

**Response:**

```json
{
  "predicted_insurance_payment": 150.0,
  "predicted_patient_payment": 25.0,
  "confidence": 0.87
}
```

**Models:** XGBoost/LightGBM with MAE <$50, R² 0.80+

---

### 3. ClaimsMLDashboard (Blazor)

**Path:** `/ClaimsMLDashboard/`  
**Port:** 5033

Real-time monitoring and data exploration.

**Pages:**

- `/` - Home
- `/dashboard` - Metrics overview
- `/extraction-monitor` - Real-time extraction progress
- `/data-explorer` - Browse CSV files (paginated)
- `/carrier-analysis` - Top carriers/plans
- `/statistics`, `/models` - Phase 2

**Tech:** Blazor Server, Bootstrap 5, SignalR

---

### 4. Chrome Extension

**Path:** `/BrowserAgent/chrome-extension/`

Adds "Analyze with AI" button to Eyefinity.

**Files:**

- `manifest.json` - Extension config (V3)
- `content.js` - DOM manipulation, data extraction, ML API calls
- `content.css` - Recommendations panel styling
- `popup.html/js` - Extension popup
- `background.js` - Service worker

**Flow:**

1. User clicks "Analyze with AI"
2. Extract claim data from DOM
3. POST to ML service
4. Display recommendations panel with priorities/confidence

**Permissions:**

- `activeTab`, `https://pm*.eyefinity.com/*`, `http://localhost:5000/*`

**Install:** `chrome://extensions/` → Developer Mode → Load unpacked

---

### 5. Browser Agent (Automation)

**Path:** `/BrowserAgent/claim_browser_agent.py`

Selenium-based automation for batch processing.

**Features:**

- Automated Eyefinity login
- Navigate to claims by number
- Extract all data
- Call ML API
- Display/apply recommendations

**Usage:**

```bash
python claim_browser_agent.py
```

---

### 6. ClaimsFeatureExtractor (.NET)

**Path:** `/ClaimsFeatureExtractor/`

Batch extract training data from SQL Server.

**Output:**

- `fully_paid_claims.csv` - 100K claims (~15 MB)
- `line_item_features.csv` - ~300K services (~50 MB)
- `carrier_plan_stats.csv` - Aggregates (~5 MB)

**Config:**

```json
{
  "MonthsToExtract": 6,
  "MaxClaims": 100000,
  "BatchSize": 2000,
  "CommandTimeoutSeconds": 600
}
```

---

## 📊 Database Schema

### Primary Tables

| Table | Rows | Purpose |
|-------|------|---------|
| `EDI835ClaimInfo` | 1.17M | Main claim records |
| `EDI835ClaimServiceInfo` | 4.86M | Service line items |
| `EDI835ClaimServiceAdjInfo` | 15.36M | Adjustments |
| `EDI835ClaimPayment` | 710K | Payments |
| `BillingClaimData` | ~1M | Denormalized view (carrier/plan names) |

**Connection:**

```text
Server=USAWSSTGWALDB20.awsnonprod.local;Database=blink;
User Id=ai_ml;Password=Eyefinity@2025;TrustServerCertificate=True;
```

⚠️ **Production:** Use Azure Key Vault or AWS Secrets Manager

---

## 🎯 Recommendation Engine

### Issue Types

| Type | Trigger | Fix | Impact |
|------|---------|-----|--------|
| `MISSING_MODIFIER` | Gap >$50, modifier empty | Add 25, EP, etc. | +$50-$200 |
| `INCORRECT_BILLING_CODE` | High variance | Alternative code | +$100-$500 |
| `UNDERPAYMENT` | Ins < predicted | File appeal | +$50-$300 |
| `PATIENT_BALANCE_DUE` | Pat < expected | Send statement | +$20-$500 |
| `TIMELY_FILING` | Days >90 | Urgent submit | Save claim |

### Confidence Thresholds

- **95%+:** Auto-apply eligible
- **85-94%:** High confidence
- **70-84%:** Medium confidence
- **<70%:** Manual review

---

## 🚀 Quick Start

### Terminal 1: ML Service
```bash
cd MLModelTraining
pip install -r requirements.txt
python ml_prediction_service.py
# http://localhost:5000
```

### Terminal 2: Dashboard
```bash
cd ClaimsMLDashboard
dotnet run
# http://localhost:5033
```

### Terminal 3: Feature Extractor (Optional)
```bash
cd ClaimsFeatureExtractor
dotnet run
```

### Browser: Chrome Extension
1. `chrome://extensions/` → Developer Mode
2. Load unpacked → `/BrowserAgent/chrome-extension/`
3. Visit Eyefinity → Click "Analyze with AI"

---

## 🧪 Testing

### Unit Tests

**Coverage:** Accessors 95%+, Engines 90%+, Managers 85%+

```bash
dotnet test
```

### Manual Testing

**ML Service:**

```bash
curl http://localhost:5000/health
```

**Chrome Extension:**

1. Load extension
2. Navigate to Eyefinity claim
3. Click "Analyze with AI"
4. Check console (F12)

---

## 📈 Development Workflow

### Branch Strategy

- `main` - Protected
- `feature/*`, `fix/*`, `refactor/*`

### Commit Convention

```text
feat: Add timely filing recommendation
fix: Correct payment variance calculation
docs: Update API documentation
```

### Code Standards

- **C#:** PascalCase, async/await, nullable types, XML docs
- **Python:** PEP 8, type hints, docstrings, Black formatter
- **JS:** ES6+, ESLint, JSDoc, Prettier

---

## 🔐 Security

- ❌ Never commit credentials
- ✅ Azure Key Vault in production
- ✅ `dotnet user-secrets` for local dev
- ✅ Input validation, parameterized queries
- ✅ CORS configured, PII masked
- ✅ TLS/SSL connections

---

## 📊 Monitoring

### Metrics

- Claims analyzed, recommendations generated
- Acceptance rate, potential recovery
- Prediction latency (p50, p95, p99)
- Model accuracy (MAE, R²)

### Alerts

- **Critical:** ML service down, DB errors, accuracy drops
- **Warning:** Slow queries, low confidence predictions

---

## 🗺️ Roadmap

### ✅ Phase 1 (Nov 2025)

- VBD framework, ML pipeline, Chrome extension, Dashboard, Feature extractor

### 🚧 Phase 2 (Dec 2025)

- Chart.js visualizations, Carrier deep-dive, Data quality dashboard

### ⏳ Phase 3 (Q1 2026)

- Auto-apply recommendations, Batch scheduling, Alerts, Scrubbing rules

### 🔮 Phase 4 (Q2 2026)

- NLP queries, Predictive analytics, Anomaly detection, Mobile app

---

## 📞 Support

### Documentation

- `README.md`, `INSTALLATION_GUIDE.md`, `DATABASE_RELATIONSHIPS.md`
- `AI_CLAIM_CORRECTION_ROADMAP.md`, `DATA_EXPLORATION_FINDINGS.md`

### Troubleshooting

**ML service not responding:**

```bash
curl http://localhost:5000/health
cd MLModelTraining && python ml_prediction_service.py
```

**DB timeout:**

```bash
cd DbConnectionTest && dotnet run
# Check VPN, verify credentials
```

**Extension not loading:**

1. `chrome://extensions/` → Check errors
2. Verify manifest.json valid
3. Reload extension (🔄)
4. Check console (F12)

---

## 📁 Project Structure

```text
Claims Assistant/
├── ClaimsMLFramework/           # .NET library (VBD)
├── ClaimsMLDashboard/           # Blazor web app
├── MLModelTraining/             # Python ML service
├── BrowserAgent/                # Chrome extension + automation
├── ClaimsFeatureExtractor/      # Batch data extraction
├── ClaimsMLConsole/             # Interactive testing
├── ClaimCorrectionUI/           # Correction workflow (Phase 2)
└── UnpaidClaimAnalyzer/         # Specialized analysis
```

---

**Built with:** .NET 8, ML.NET, Python, XGBoost, Blazor, Chrome APIs, SQL Server 2022
