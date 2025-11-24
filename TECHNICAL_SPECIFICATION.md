# Claims Assistant - Technical Specification
**Version:** 1.0  
**Date:** November 2025  
**Status:** Production Ready

## Executive Summary

The Claims Assistant is a machine learning-powered insurance pricing prediction system that provides real-time estimates for optical orders. The system consists of three primary components: a browser extension, a .NET Dashboard API, and a Python ML prediction service.

---

## 1. System Architecture

### 1.1 Component Overview

```
┌─────────────────────────────────────────────────────────────┐
│  BROWSER TIER                                                │
│  ┌──────────────────────────────────────────────────────┐   │
│  │  Chrome Extension (JavaScript)                        │   │
│  │  - Content scripts inject into Eyefinity pages        │   │
│  │  - Intercepts API calls                               │   │
│  │  - Maps items to V-codes                              │   │
│  │  - Displays predictions                               │   │
│  └──────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────┘
                         ↓ HTTPS
┌─────────────────────────────────────────────────────────────┐
│  APPLICATION TIER                                            │
│  ┌──────────────────────────────────────────────────────┐   │
│  │  Dashboard API (.NET 8 / ASP.NET Core)               │   │
│  │  - REST API endpoints                                 │   │
│  │  - Business logic layer                               │   │
│  │  - Data validation                                    │   │
│  │  - ML service orchestration                           │   │
│  └──────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────┘
                         ↓ HTTPS
┌─────────────────────────────────────────────────────────────┐
│  ML TIER                                                     │
│  ┌──────────────────────────────────────────────────────┐   │
│  │  ML Service (Python 3.11 / FastAPI)                  │   │
│  │  - XGBoost model hosting                             │   │
│  │  - Carrier-specific model routing                    │   │
│  │  - Feature engineering                               │   │
│  │  - Prediction generation                             │   │
│  └──────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────┘
                         ↓ SQL
┌─────────────────────────────────────────────────────────────┐
│  DATA TIER                                                   │
│  ┌──────────────────────────────────────────────────────┐   │
│  │  SQL Server 2022                                     │   │
│  │  - Historical claims data                            │   │
│  │  - Patient records                                   │   │
│  │  - Eligibility information                           │   │
│  │  - Procedure code mappings                           │   │
│  └──────────────────────────────────────────────────────┘   │
└─────────────────────────────────────────────────────────────┘
```

### 1.2 Technology Stack

| Layer | Technology | Version | Purpose |
|-------|-----------|---------|---------|
| **Browser** | JavaScript ES6+ | Current | Extension logic |
| **Browser** | Chrome Extension API | Manifest V3 | Browser integration |
| **API** | .NET | 8.0 | Runtime framework |
| **API** | ASP.NET Core | 8.0 | Web API |
| **API** | C# | 12 | Programming language |
| **API** | Entity Framework Core | 8.0 | ORM (planned) |
| **ML Service** | Python | 3.11+ | Runtime |
| **ML Service** | FastAPI | 0.104+ | Web framework |
| **ML Service** | XGBoost | 2.0+ | ML library |
| **ML Service** | Pandas | 2.1+ | Data processing |
| **ML Service** | NumPy | 1.26+ | Numerical ops |
| **ML Service** | Scikit-learn | 1.3+ | Model tools |
| **Database** | SQL Server | 2022 | Data persistence |
| **Logging** | Serilog | 3.1+ | Structured logging |

---

## 2. Database Schema

### 2.1 Required Tables

#### **Claims** (Historical data for training)
```sql
CREATE TABLE Claims (
    ClaimId INT PRIMARY KEY IDENTITY,
    PatientInternalId INT NOT NULL,
    OfficeExternalId VARCHAR(50) NOT NULL,
    CarrierName NVARCHAR(100) NOT NULL,
    PlanName NVARCHAR(200),
    ProcedureCode VARCHAR(10) NOT NULL,
    InsurancePayment DECIMAL(10,2),
    PatientPayment DECIMAL(10,2),
    RetailPrice DECIMAL(10,2),
    ServiceDate DATE NOT NULL,
    ClaimDate DATE,
    OrderType CHAR(1), -- E=Eyeglass, C=Contact, M=Medical
    CreatedDate DATETIME2 DEFAULT GETDATE(),
    INDEX IX_Claims_Carrier (CarrierName, ProcedureCode),
    INDEX IX_Claims_Date (ServiceDate)
);
```

#### **InsProcedureCode** (V-code mappings)
```sql
CREATE TABLE InsProcedureCode (
    Id INT PRIMARY KEY IDENTITY,
    ProcedureCode VARCHAR(10) NOT NULL,
    Description NVARCHAR(200),
    ItemID VARCHAR(50),           -- Maps to Item.ItemId
    ItemGroupId INT,              -- Maps to Item.ID where GroupFlag=1
    ItemType INT,
    ItemGroupName NVARCHAR(100),
    Active BIT DEFAULT 1,
    CreatedDate DATETIME2 DEFAULT GETDATE(),
    INDEX IX_ProcCode (ProcedureCode),
    INDEX IX_ItemGroup (ItemGroupId),
    INDEX IX_ItemID (ItemID)
);
```

#### **Item** (Eyefinity catalog items)
```sql
CREATE TABLE Item (
    ID INT PRIMARY KEY,
    ItemId VARCHAR(50),
    ItemNum VARCHAR(50),
    ItemName NVARCHAR(200),
    ItemType INT,
    ItemGroupId INT,              -- References Item.ID where GroupFlag=1
    GroupFlag BIT DEFAULT 0,      -- 1 = This is a group
    RetailPrice DECIMAL(10,2),
    Active BIT DEFAULT 1,
    INDEX IX_Item_ItemId (ItemId),
    INDEX IX_Item_Group (ItemGroupId),
    INDEX IX_Item_GroupFlag (GroupFlag) WHERE GroupFlag = 1
);
```

#### **Patient** (Optometric records)
```sql
CREATE TABLE Patient (
    PatientInternalId INT PRIMARY KEY IDENTITY,
    FirstName NVARCHAR(100),
    LastName NVARCHAR(100),
    DateOfBirth DATE,
    Sex CHAR(1),
    CreatedDate DATETIME2 DEFAULT GETDATE()
);
```

#### **Eligibility** (Insurance eligibility)
```sql
CREATE TABLE Eligibility (
    PreliminaryEligibilityInternalId INT PRIMARY KEY IDENTITY,
    PatientInternalId INT NOT NULL,
    CarrierName NVARCHAR(100),
    PlanName NVARCHAR(200),
    EffectiveDate DATE,
    TerminationDate DATE,
    FrameBenefit DECIMAL(10,2),
    LensBenefit DECIMAL(10,2),
    ContactBenefit DECIMAL(10,2),
    Frequency INT, -- months
    FOREIGN KEY (PatientInternalId) REFERENCES Patient(PatientInternalId)
);
```

### 2.2 Database Sizing

| Table | Estimated Rows | Growth Rate | Retention |
|-------|---------------|-------------|-----------|
| Claims | 500K - 5M | 50K/month | 5 years |
| InsProcedureCode | 500 | Minimal | Permanent |
| Item | 10K - 50K | Low | Permanent |
| Patient | 100K - 1M | 2K/month | Permanent |
| Eligibility | 100K - 1M | 2K/month | 2 years |

### 2.3 Indexing Strategy

**Performance Indexes:**
```sql
-- Claims query optimization
CREATE INDEX IX_Claims_Training 
ON Claims(CarrierName, ProcedureCode, ServiceDate)
INCLUDE (InsurancePayment, PatientPayment);

-- Procedure code lookup
CREATE INDEX IX_ProcCode_Lookup
ON InsProcedureCode(ItemGroupId, ItemID, ItemType)
INCLUDE (ProcedureCode, Description);
```

---

## 3. API Specifications

### 3.1 Dashboard API Endpoints

**Base URL:** `http://localhost:5033/api` (dev) | `https://claims-api.domain.com/api` (prod)

#### **POST /pricing/predict**
Predicts insurance and patient payment for an order.

**Request:**
```json
{
  "officeExternalId": "936",
  "patientInternalId": 12345,
  "eligibilityId": 67890,
  "orderType": "E",
  "carrierName": "VSP",
  "planName": "VSP Premier",
  "items": [
    {
      "procedureCode": "V2781",
      "description": "Premium Progressive",
      "retailPrice": 250.00
    },
    {
      "procedureCode": "V2783",
      "description": "High Index 1.67",
      "retailPrice": 120.00
    }
  ]
}
```

**Response:**
```json
{
  "estimatedInsurancePayment": 195.00,
  "estimatedPatientPayment": 175.00,
  "estimatedTotalPayment": 370.00,
  "confidence": 0.87,
  "carrierName": "VSP",
  "planName": "VSP Premier",
  "modelUsed": "vsp_xgboost_v1",
  "lineItems": [
    {
      "procedureCode": "V2781",
      "description": "Premium Progressive",
      "insurancePayment": 150.00,
      "patientPayment": 100.00,
      "totalPayment": 250.00,
      "retailPrice": 250.00,
      "confidence": 0.89
    },
    {
      "procedureCode": "V2783",
      "description": "High Index 1.67",
      "insurancePayment": 45.00,
      "patientPayment": 75.00,
      "totalPayment": 120.00,
      "retailPrice": 120.00,
      "confidence": 0.85
    }
  ]
}
```

### 3.2 ML Service Endpoints

**Base URL:** `http://localhost:5001` (dev) | `https://ml-service.domain.com` (prod)

#### **POST /predict**
Raw ML prediction for a single procedure code.

**Request:**
```json
{
  "carrierName": "VSP",
  "planName": "VSP Premier",
  "procedureCode": "V2781",
  "patientAge": 52,
  "serviceDate": "2025-11-24"
}
```

**Response:**
```json
{
  "predictedInsPayment": 150.00,
  "predictedPatPayment": 100.00,
  "confidence": 0.89,
  "modelUsed": "vsp_xgboost_v1",
  "features": {
    "carrier_encoded": 5,
    "plan_encoded": 12,
    "procedure_encoded": 45,
    "age_bucket": 3
  }
}
```

---

## 4. ML Model Specifications

### 4.1 Model Architecture

**Algorithm:** XGBoost Gradient Boosting  
**Type:** Regression (two targets)  
**Targets:**
- InsurancePayment (primary)
- PatientPayment (primary)

### 4.2 Features

| Feature | Type | Encoding | Description |
|---------|------|----------|-------------|
| CarrierName | Categorical | Label | Insurance carrier |
| PlanName | Categorical | Label | Specific plan |
| ProcedureCode | Categorical | Label | V-code |
| PatientAge | Numerical | Binned | Age in years |
| ServiceDate | Temporal | Extracted | Year, month, day of week |

### 4.3 Training Data Requirements

**Minimum Samples:**
- Per carrier: 10,000+ claims
- Per procedure code: 100+ claims
- Overall: 100,000+ claims

**Data Quality:**
- No nulls in target variables
- Positive payment amounts only
- Service date within 3-5 years
- Validated procedure codes

### 4.4 Model Files

```
/MLService/models/
├── vsp_insurance_payment_v1.joblib
├── vsp_patient_payment_v1.joblib
├── eyemed_insurance_payment_v1.joblib
├── eyemed_patient_payment_v1.joblib
├── uhc_insurance_payment_v1.joblib
├── uhc_patient_payment_v1.joblib
├── encoders/
│   ├── vsp_carrier_encoder.joblib
│   ├── vsp_plan_encoder.joblib
│   └── vsp_procedure_encoder.joblib
└── metadata/
    ├── vsp_model_info.json
    └── training_history.json
```

---

## 5. Browser Extension Specifications

### 5.1 Manifest Configuration

**Name:** Claims Assistant - ML Pricing  
**Version:** 1.0.0  
**Manifest Version:** 3  

**Permissions:**
- `activeTab`
- `storage`

**Host Permissions:**
- `https://*.eyefinity.com/*`
- `http://localhost:5033/*`

### 5.2 Content Scripts

**Injection Points:**
- URL Pattern: `https://*.eyefinity.com/*/Patient/EyeglassOrder*`
- Run At: `document_start`
- World: `MAIN` (for interceptor)

**Files:**
- `interceptor.js` - XHR/Fetch interception
- `content.js` - Main logic, procedure code mapping
- `pricing-overlay.css` - UI styles

### 5.3 Procedure Code Mapping Logic

**Priority System:**
1. **ItemGroupId** (highest priority) - 49 mappings
2. **ItemId** (medium priority) - 36 mappings
3. **Pattern Matching** (fallback) - ItemType + ItemName

**Mapping Storage:**
```javascript
const ITEM_GROUP_MAPPINGS = {
    197432: { code: 'V2781', description: 'Premium Progressive' },
    197430: { code: 'V2762', description: 'Polarized' },
    // ... 47 more
};

const ITEM_ID_MAPPINGS = {
    'P167': { code: 'V2783', description: 'High Index 1.67' },
    'FT35': { code: 'V2219', description: 'Flat Top 35' },
    // ... 34 more
};
```

---

## 6. Infrastructure Requirements

### 6.1 Development Environment

| Component | Specification |
|-----------|--------------|
| OS | Windows 10/11 or macOS 12+ or Ubuntu 20.04+ |
| CPU | 4+ cores |
| RAM | 16 GB minimum |
| Disk | 50 GB SSD |
| .NET SDK | 8.0.x |
| Python | 3.11+ |
| Node.js | 18+ (for extension development) |
| SQL Server | 2022 Developer Edition or Express |

### 6.2 Production Environment

| Component | Minimum | Recommended |
|-----------|---------|-------------|
| **Dashboard API** | 2 vCPU, 4 GB RAM | 4 vCPU, 8 GB RAM |
| **ML Service** | 4 vCPU, 8 GB RAM | 8 vCPU, 16 GB RAM |
| **SQL Server** | 4 vCPU, 16 GB RAM | 8 vCPU, 32 GB RAM |
| **Storage** | 100 GB SSD | 500 GB SSD |
| **Network** | 100 Mbps | 1 Gbps |

### 6.3 Deployment Architecture

**Option 1: On-Premises**
```
Internet → Firewall → Reverse Proxy (IIS/Nginx)
                      ↓
                  Dashboard API (IIS/.NET)
                      ↓
                  ML Service (Python/Gunicorn)
                      ↓
                  SQL Server (Standalone)
```

**Option 2: Cloud (Azure)**
```
Azure Front Door
    ↓
App Service (Dashboard API)
    ↓
Container Instance (ML Service)
    ↓
Azure SQL Database
```

---

## 7. Security Specifications

### 7.1 Authentication & Authorization

**Dashboard API:**
- OAuth 2.0 / Azure AD integration (planned)
- API Key authentication for extension (current)
- CORS restricted to `*.eyefinity.com`

**ML Service:**
- Internal network only
- API key from Dashboard API
- No public internet access

### 7.2 Data Protection

**In Transit:**
- TLS 1.2+ for all HTTPS endpoints
- Certificate pinning for extension → API

**At Rest:**
- SQL Server TDE (Transparent Data Encryption)
- Encrypted backups
- Encrypted model files

**PII Handling:**
- No patient names in ML training data
- Patient ID anonymization in logs
- HIPAA compliance considerations

### 7.3 Network Security

**Firewall Rules:**
```
Allow:
- Extension → Dashboard API (HTTPS/443)
- Dashboard API → ML Service (HTTP/5001 internal)
- ML Service → SQL Server (TCP/1433 internal)

Deny:
- Direct internet → ML Service
- Direct internet → SQL Server
```

---

## 8. Performance Requirements

### 8.1 Response Time SLAs

| Operation | Target | Maximum |
|-----------|--------|---------|
| Single prediction | <500ms | 1000ms |
| Order prediction (5 items) | <1000ms | 2000ms |
| Model loading | <2s | 5s |
| Database query | <200ms | 500ms |

### 8.2 Throughput

| Component | Target | Peak |
|-----------|--------|------|
| Dashboard API | 100 req/sec | 500 req/sec |
| ML Service | 200 predictions/sec | 1000 predictions/sec |
| Database | 500 queries/sec | 2000 queries/sec |

### 8.3 Concurrency

- Dashboard API: 50 concurrent requests
- ML Service: 100 concurrent predictions
- SQL Server: 200 concurrent connections

---

## 9. Monitoring & Logging

### 9.1 Application Logs

**Dashboard API (Serilog):**
```csharp
Log.Information("Prediction request for Patient {PatientId}, Carrier {Carrier}", 
    patientId, carrierName);
Log.Warning("Low confidence prediction: {Confidence}", confidence);
Log.Error(ex, "Prediction failed for {ProcedureCode}", procedureCode);
```

**ML Service (Python logging):**
```python
logger.info(f"Prediction for carrier={carrier}, code={proc_code}")
logger.warning(f"Model not found for carrier={carrier}")
logger.error(f"Prediction error: {str(e)}")
```

### 9.2 Metrics

**Key Metrics to Track:**
- Prediction accuracy (R² score)
- Response time percentiles (p50, p95, p99)
- Error rates by carrier
- Model confidence distribution
- Cache hit rate
- Database connection pool usage

### 9.3 Alerting

**Critical Alerts:**
- API downtime > 1 minute
- ML service error rate > 5%
- Database connection failures
- Model prediction accuracy drop > 10%

**Warning Alerts:**
- Response time > 2 seconds
- Confidence < 60% on >20% of predictions
- Disk space < 20%

---

## 10. Deployment Procedures

### 10.1 Initial Setup

**1. Database Setup:**
```sql
-- Create database
CREATE DATABASE ClaimsML;

-- Run schema scripts
EXEC sp_executesql @sql = '... CREATE TABLE Claims ...';

-- Load historical data
BULK INSERT Claims FROM 'historical_claims.csv';

-- Create indexes
CREATE INDEX IX_Claims_Training ON Claims(...);
```

**2. ML Model Training:**
```bash
cd MLService/training
python train_models.py --carrier VSP --min-samples 10000
python train_models.py --carrier EyeMed --min-samples 10000
```

**3. Dashboard API:**
```bash
cd ClaimsMLDashboard
dotnet restore
dotnet build --configuration Release
dotnet publish -c Release -o ./publish
```

**4. ML Service:**
```bash
cd MLService
python -m venv venv
source venv/bin/activate
pip install -r requirements.txt
uvicorn main:app --host 0.0.0.0 --port 5001
```

**5. Browser Extension:**
```
1. Open chrome://extensions
2. Enable Developer Mode
3. Load unpacked → select /BrowserExtension folder
4. Configure API URL in extension settings
```

### 10.2 Update Procedures

**Model Retraining (Monthly):**
```bash
# Extract latest data
python extract_training_data.py --days 90

# Train models
python train_models.py --all-carriers

# Validate models
python validate_models.py --threshold 0.80

# Deploy to production
./deploy_models.sh
```

**Code Deployment:**
```bash
# Dashboard API
dotnet publish -c Release
systemctl restart claimsml-api

# ML Service
git pull origin main
systemctl restart claimsml-ml

# Browser Extension
# Users manually update from Chrome Web Store
```

---

## 11. Testing Requirements

### 11.1 Unit Tests

**.NET Dashboard API:**
```csharp
[Fact]
public async Task PredictPricing_ValidRequest_ReturnsSuccess()
{
    // Arrange
    var request = new BrowserOrderRequest { ... };
    
    // Act
    var result = await _controller.PredictPricing(request);
    
    // Assert
    Assert.True(result.IsSuccess);
    Assert.InRange(result.Data.Confidence, 0, 1);
}
```

**Python ML Service:**
```python
def test_predict_valid_carrier():
    response = client.post("/predict", json={
        "carrierName": "VSP",
        "procedureCode": "V2781",
        "patientAge": 50
    })
    assert response.status_code == 200
    assert response.json()["predictedInsPayment"] > 0
```

### 11.2 Integration Tests

**End-to-End Flow:**
1. Extension sends order data to Dashboard API
2. Dashboard API calls ML Service
3. ML Service returns predictions
4. Dashboard API aggregates results
5. Extension displays predictions

### 11.3 Performance Tests

**Load Testing:**
```bash
# Apache Bench
ab -n 1000 -c 50 http://localhost:5033/api/pricing/predict

# Expected: >100 req/sec, <500ms average
```

---

## 12. Backup & Recovery

### 12.1 Database Backups

**Schedule:**
- Full backup: Daily at 2:00 AM
- Differential: Every 6 hours
- Transaction log: Every 15 minutes

**Retention:**
- Daily backups: 30 days
- Monthly backups: 1 year

### 12.2 Model Backups

**Strategy:**
- Version control all trained models with Git LFS
- Keep last 3 versions in production
- Store training data snapshots for reproducibility

### 12.3 Recovery Procedures

**RTO (Recovery Time Objective):** 4 hours  
**RPO (Recovery Point Objective):** 15 minutes

---

## 13. Compliance & Governance

### 13.1 HIPAA Considerations

- **PHI Minimization:** No patient names in ML data
- **Access Controls:** Role-based access to data
- **Audit Logging:** All data access logged
- **Encryption:** TDE for database, TLS for transit

### 13.2 Data Retention

| Data Type | Retention Period | Disposal Method |
|-----------|------------------|-----------------|
| Claims (training) | 5 years | Secure deletion |
| Predictions | 1 year | Automatic purge |
| Audit logs | 7 years | Archive to cold storage |
| Patient data | Per regulation | Anonymization |

---

## 14. API Client Examples

### 14.1 JavaScript (Browser Extension)

```javascript
const response = await fetch('http://localhost:5033/api/pricing/predict', {
    method: 'POST',
    headers: {
        'Content-Type': 'application/json',
        'X-API-Key': 'your-api-key'
    },
    body: JSON.stringify({
        officeExternalId: '936',
        patientInternalId: 12345,
        items: [
            { procedureCode: 'V2781', retailPrice: 250.00 }
        ]
    })
});

const result = await response.json();
console.log('Prediction:', result);
```

### 14.2 C# (.NET Client)

```csharp
var client = new HttpClient();
var request = new BrowserOrderRequest
{
    OfficeExternalId = "936",
    PatientInternalId = 12345,
    Items = new List<OrderItem>
    {
        new OrderItem { ProcedureCode = "V2781", RetailPrice = 250.00m }
    }
};

var response = await client.PostAsJsonAsync(
    "http://localhost:5033/api/pricing/predict", 
    request);
    
var result = await response.Content.ReadFromJsonAsync<OrderPricingResult>();
```

---

## 15. Appendices

### A. Glossary

| Term | Definition |
|------|------------|
| **V-Code** | HCPCS Level II vision procedure code (V2020-V2799) |
| **ItemGroupId** | Eyefinity product group identifier |
| **ItemId** | Eyefinity individual item SKU |
| **Carrier** | Insurance company (VSP, EyeMed, etc.) |
| **Plan** | Specific insurance plan within a carrier |
| **XGBoost** | Extreme Gradient Boosting ML algorithm |

### B. Related Documents

- `/SERVICE_OVERVIEW.md` - High-level system overview
- `/ADDING_PROCEDURE_CODES.md` - How to add new V-codes
- `/COMPLETE_VCODE_REFERENCE.md` - All V-codes with mapping status
- `/BrowserExtension/CONFIGURATION.md` - Extension setup guide
- `/PROCEDURE_CODE_INTEGRATION.md` - Technical integration details

### C. Contact Information

**Project Lead:** David Walker  
**Repository:** `/Users/daviwa2@vsp.com/Claims Assistant`  
**Documentation:** See README.md files in each component folder

---

**Document Version:** 1.0  
**Last Updated:** November 24, 2025  
**Review Cycle:** Quarterly
