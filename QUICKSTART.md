# Claims ML Framework - Quick Start Guide

## ✅ Setup Complete!

Your Claims ML Framework is ready to use. The framework successfully connects to:
- **Server**: USAWSSTGWALDB20.awsnonprod.local
- **Database**: blink
- **Credentials**: ai_ml / Eyefinity@2025

## 🚀 Run the Interactive Console

```bash
cd "/Users/daviwa2@vsp.com/Claims Assistant/ClaimsMLConsole"
dotnet run
```

## 📊 What You Can Do

### 1. **Claims Analysis**
Analyze payment patterns, top procedures, and detect anomalies:
- Payment rates and charge/payment ratios
- Statistical analysis of 1.17M claims
- Anomaly detection using 3-sigma rule

### 2. **Train ML Models**
Build predictive models using ML.NET:
- **Payment Prediction**: Forecast claim payment amounts
- **Denial Risk**: Predict likelihood of claim denial
- Uses FastTree algorithm with auto-tuning

### 3. **Generate Reports**
Create comprehensive insights with:
- Executive summary
- Detailed statistics
- JSON export for further analysis

### 4. **Export Data**
Export to CSV for external tools:
- Claims data with filters
- Procedure statistics
- Custom date ranges

## 📈 Database Tables Available

| Table | Records | Description |
|-------|---------|-------------|
| EDI835ClaimInfo | 1,172,901 | Main claim records |
| EDI835ClaimServiceInfo | 4,866,192 | Service line items |
| EDI835ClaimServiceAdjInfo | 15,366,366 | Adjustments |
| EDI835ClaimPayment | 710,484 | Payments |
| ClaimGenerationStatus | 70,777 | Status tracking |

## 💻 Example: Programmatic Usage

```csharp
using ClaimsMLFramework.Application.Engines;
using ClaimsMLFramework.Infrastructure.Accessors;
using Microsoft.Extensions.Logging;

// Setup
var loggerFactory = LoggerFactory.Create(b => b.AddConsole());
var connectionString = "Server=USAWSSTGWALDB20...";

var claimAccessor = new ClaimInfoAccessor(
    connectionString, 
    loggerFactory.CreateLogger<ClaimInfoAccessor>());

var analysisEngine = new ClaimAnalysisEngine(
    claimAccessor, 
    serviceAccessor, 
    loggerFactory.CreateLogger<ClaimAnalysisEngine>());

// Analyze last 30 days
var result = await analysisEngine.AnalyzePaymentPatternsAsync(
    DateTime.Today.AddDays(-30), 
    DateTime.Today);

if (result.IsSuccess)
{
    Console.WriteLine($"Payment Rate: {result.Data.PaymentRate:F2}%");
    Console.WriteLine($"Total Claims: {result.Data.TotalClaims:N0}");
}
```

## 🏗️ Architecture Overview

```
Managers (Orchestration)
    ↓
Engines (Business Logic + ML)
    ↓
Accessors (Pure Data Access)
    ↓
SQL Server Database
```

**Key Benefits:**
- ✅ Clean separation of concerns (VBD architecture)
- ✅ Type-safe Result pattern
- ✅ Comprehensive error handling
- ✅ Async/await throughout
- ✅ Structured logging with Serilog

## 📝 Common Tasks

### Analyze Last 30 Days
Run the console → Option 1 → View results

### Train ML Models
Run the console → Option 2 → Wait 2-3 minutes

### Export Data
Run the console → Option 4 → Enter date range

### Generate Full Report
Run the console → Option 3 → Check JSON output

## 🔒 Security Note

The connection string is currently in `appsettings.json` for development.

**For production:**
1. Use Azure Key Vault or AWS Secrets Manager
2. Enable user secrets for local dev
3. Never commit credentials

## 📚 Next Steps

1. **Explore the Data**: Run analysis on different date ranges
2. **Train Models**: Build predictive models with your data
3. **Customize**: Add new engines or accessors for specific needs
4. **Integrate**: Use as a library in larger applications
5. **Test**: Add unit and integration tests
6. **Monitor**: Set up logging and metrics

## 🆘 Troubleshooting

### Connection Failed
- Verify VPN connection to AWS
- Check credentials in appsettings.json
- Test with DbConnectionTest utility

### Build Errors
```bash
cd ClaimsMLFramework
dotnet clean
dotnet restore
dotnet build
```

### Out of Memory
- Reduce MaxTrainingRows in appsettings.json
- Use smaller date ranges
- Process data in batches

## 📖 Full Documentation

See `README.md` for:
- Detailed architecture
- Complete API reference
- Testing guidelines
- Contributing standards

---

**Ready to analyze your claims data!** 🎉

Run: `cd ClaimsMLConsole && dotnet run`
