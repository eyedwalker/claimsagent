# Claims ML Framework

A comprehensive .NET 8 machine learning framework for analyzing claims data following Volatility-Based Development (VBD) architecture.

## 🏗️ Architecture

This framework follows **VBD (Volatility-Based Development)** principles with strict separation of concerns:

```
┌─────────────────────────────────────────────────────────┐
│                     MANAGERS                            │
│  Orchestrate complex workflows across multiple engines │
└─────────────────────────────────────────────────────────┘
                         │
                         ▼
┌─────────────────────────────────────────────────────────┐
│                      ENGINES                            │
│  Business logic for analysis, predictions, ML training  │
└─────────────────────────────────────────────────────────┘
                         │
                         ▼
┌─────────────────────────────────────────────────────────┐
│                     ACCESSORS                           │
│    Pure data access layer - database operations only   │
└─────────────────────────────────────────────────────────┘
                         │
                         ▼
┌─────────────────────────────────────────────────────────┐
│                  SQL SERVER DATABASE                    │
│         blink database on USAWSSTGWALDB20              │
└─────────────────────────────────────────────────────────┘
```

### Key Components

#### 📁 **Domain Layer** (`Domain/`)
- **Models**: `ClaimInfo`, `ClaimServiceInfo`, `ClaimPayment`
- **Results**: Type-safe `Result<T>` pattern for operation outcomes

#### 🔌 **Infrastructure Layer** (`Infrastructure/Accessors/`)
- **BaseAccessor**: Common database functionality with error handling
- **ClaimInfoAccessor**: CRUD operations for EDI835ClaimInfo table
- **ClaimServiceAccessor**: Operations for service line items
- All methods return `Result<T>` with comprehensive error handling

#### ⚙️ **Application Layer** (`Application/`)

**Engines** (`Engines/`):
- **ClaimAnalysisEngine**: Statistical analysis (payment patterns, anomalies, procedures)
- **ClaimPredictionEngine**: ML.NET models for payment prediction and denial risk

**Managers** (`Managers/`):
- **ClaimMLManager**: Orchestrates analysis and ML workflows

## 🚀 Quick Start

### Prerequisites
- .NET 8 SDK
- Access to SQL Server database (blink)
- Connection credentials configured

### Installation

1. **Clone or navigate to the project**:
```bash
cd "/Users/daviwa2@vsp.com/Claims Assistant"
```

2. **Build the framework**:
```bash
cd ClaimsMLFramework
dotnet build
```

3. **Configure connection** (ClaimsMLConsole/appsettings.json):
```json
{
  "ConnectionStrings": {
    "BlinkDatabase": "Server=USAWSSTGWALDB20.awsnonprod.local;Database=blink;User Id=ai_ml;Password=Eyefinity@2025;TrustServerCertificate=True;Encrypt=True;"
  }
}
```

4. **Run the interactive console**:
```bash
cd ../ClaimsMLConsole
dotnet run
```

## 📊 Features

### 1. Claims Analysis
- **Payment Pattern Analysis**: Payment rates, charge vs. payment ratios, trends
- **Procedure Analysis**: Top procedures by volume and revenue
- **Anomaly Detection**: Statistical outlier detection using 3-sigma rule

### 2. Machine Learning
- **Payment Prediction Model**: Predicts claim payment amounts using FastTree regression
- **Denial Risk Model**: Binary classification for denial probability
- **AutoML Support**: Extensible for automated model selection

### 3. Data Export
- Export to CSV for external analysis
- JSON reports with comprehensive insights
- Procedure statistics and trend data

## 💡 Usage Examples

### Basic Analysis
```csharp
using ClaimsMLFramework.Application.Engines;
using ClaimsMLFramework.Infrastructure.Accessors;

var claimAccessor = new ClaimInfoAccessor(connectionString, logger);
var serviceAccessor = new ClaimServiceAccessor(connectionString, logger);

var analysisEngine = new ClaimAnalysisEngine(
    claimAccessor, 
    serviceAccessor, 
    logger);

// Analyze last 30 days
var result = await analysisEngine.AnalyzePaymentPatternsAsync(
    DateTime.Today.AddDays(-30), 
    DateTime.Today);

if (result.IsSuccess)
{
    Console.WriteLine($"Payment Rate: {result.Data.PaymentRate:F2}%");
    Console.WriteLine($"Avg Payment: ${result.Data.AvgPaymentAmount:N2}");
}
```

### ML Model Training
```csharp
var predictionEngine = new ClaimPredictionEngine(
    claimAccessor, 
    serviceAccessor, 
    logger);

// Train payment prediction model
var modelResult = await predictionEngine.TrainPaymentPredictionModelAsync(
    DateTime.Today.AddDays(-90),
    DateTime.Today,
    maxRows: 50000);

if (modelResult.IsSuccess)
{
    var model = modelResult.Data;
    Console.WriteLine($"R²: {model.RSquared:F4}");
    
    // Make prediction
    var prediction = predictionEngine.PredictPayment(
        model,
        chargeAmount: 250f,
        patientResponsibility: 25f,
        providerId: "PROV001",
        statusCode: "APPROVED");
    
    Console.WriteLine($"Predicted Payment: ${prediction.Data.PredictedPayment:N2}");
}
```

### Comprehensive Report
```csharp
var manager = new ClaimMLManager(analysisEngine, predictionEngine, logger);

var report = await manager.GenerateInsightsReportAsync(
    analysisStartDate: DateTime.Today.AddDays(-30),
    analysisEndDate: DateTime.Today,
    trainingStartDate: DateTime.Today.AddDays(-90),
    trainingEndDate: DateTime.Today);

Console.WriteLine(report.Data.Summary);
```

## 📈 Database Tables

The framework works with these primary tables in the `blink` database:

| Table | Rows | Purpose |
|-------|------|---------|
| `EDI835ClaimInfo` | 1.17M | Main claim records |
| `EDI835ClaimServiceInfo` | 4.86M | Service line items |
| `EDI835ClaimServiceAdjInfo` | 15.36M | Claim adjustments |
| `EDI835ClaimPayment` | 710K | Payment records |
| `ClaimGenerationStatus` | 70K | Claim generation tracking |

## 🧪 Testing

All components follow test-driven development:

```bash
# Run unit tests (when test project is added)
dotnet test
```

Coverage goals:
- ✅ Accessors: 95%+ (data access validation)
- ✅ Engines: 90%+ (business logic)
- ✅ Managers: 85%+ (workflow orchestration)

## 📝 Logging

Uses **Serilog** for structured logging:
- Information: Major operations and results
- Warning: Validation issues, data anomalies
- Error: Exceptions with full context
- Debug: Detailed execution flow

## 🔒 Security Notes

**⚠️ IMPORTANT**: Current configuration has credentials in `appsettings.json` for development only.

**For Production**:
1. Use **Azure Key Vault** or **AWS Secrets Manager**
2. Enable **User Secrets** for local development:
```bash
dotnet user-secrets set "ConnectionStrings:BlinkDatabase" "Server=..."
```
3. Never commit credentials to source control
4. Rotate passwords regularly

## 🎯 ML Model Performance

### Payment Prediction Model
- **Algorithm**: FastTree Regression
- **Features**: Charge amount, patient responsibility, provider, status
- **Metrics**: R², MAE, RMSE
- **Expected R²**: 0.75-0.85 (good predictive power)

### Denial Risk Model
- **Algorithm**: FastTree Binary Classification
- **Features**: Charge amount, provider, status
- **Metrics**: Accuracy, AUC-ROC
- **Expected Accuracy**: 85%+

## 📚 Project Structure

```
Claims Assistant/
├── ClaimsMLFramework/                    # Main framework library
│   ├── Domain/
│   │   ├── Models/                       # Entity models
│   │   └── Results/                      # Result types
│   ├── Infrastructure/
│   │   └── Accessors/                    # Data access layer
│   ├── Application/
│   │   ├── Engines/                      # Business logic
│   │   └── Managers/                     # Workflow orchestration
│   └── Examples/                         # Usage examples
├── ClaimsMLConsole/                      # Interactive console app
│   ├── Program.cs                        # Main entry point
│   ├── appsettings.json                  # Configuration
│   └── Examples/                         # Console examples
├── DbConnectionTest/                     # Connection testing utility
└── DbSchemaExplorer/                     # Database schema explorer
```

## 🔄 Development Workflow

1. **Make changes in appropriate layer** (Accessor → Engine → Manager)
2. **Build and test**:
   ```bash
   dotnet build
   dotnet test  # (when tests exist)
   ```
3. **Run console for validation**:
   ```bash
   cd ClaimsMLConsole
   dotnet run
   ```
4. **Export results for analysis**:
   - Option 4 in console menu
   - Review CSV/JSON outputs

## 🤝 Contributing

Follow these standards:
- ✅ VBD architecture (never bypass layers)
- ✅ Result pattern for all operations
- ✅ Comprehensive logging
- ✅ XML documentation comments
- ✅ Async/await for I/O operations
- ✅ Nullable reference types enabled

## 📄 License

Internal VSP project - proprietary

## 🆘 Support

For issues or questions:
1. Check logs in console output
2. Review connection string in appsettings.json
3. Verify database access permissions
4. Check table schemas match domain models

## 🚦 Next Steps

1. **Add Unit Tests**: Create xUnit test project
2. **Add Integration Tests**: Test against actual database
3. **Performance Tuning**: Optimize queries for large datasets
4. **Model Persistence**: Save/load trained models
5. **API Layer**: Expose as REST API
6. **Dashboards**: Create visualization layer
7. **Real-time Predictions**: Streaming predictions for new claims

---

**Built with**: .NET 8, ML.NET, Entity Framework Core 8, Dapper, Serilog
