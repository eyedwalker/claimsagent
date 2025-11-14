# Claims ML Dashboard

## Overview
Web-based dashboard for managing and viewing Claims Payment Prediction ML project.

## Features

### ✅ Phase 1 (Current)
- **Dashboard** - Overview of extraction status, top carriers, payment statistics
- **Data Explorer** - Browse extracted CSV files with pagination
- **Navigation** - Clean, modern UI with Bootstrap

### 🚧 Phase 2 (Coming Soon)
- **Statistics** - Detailed carrier/plan/procedure statistics
- **ML Models** - Train, evaluate, and deploy prediction models
- **Charts** - Visualization of payment patterns and variance

## Technology Stack
- **Framework:** Blazor Web App (.NET 8)
- **UI:** Bootstrap 5
- **Icons:** Bootstrap Icons
- **Rendering:** Interactive Server

## Usage

### Start the Dashboard
```bash
cd ClaimsMLDashboard
dotnet run
```

Then open browser to: **http://localhost:5000**

### Pages

| Page | Route | Description |
|------|-------|-------------|
| Home | `/` | Welcome page |
| Dashboard | `/dashboard` | Main overview with metrics |
| Data Explorer | `/data-explorer` | Browse CSV data files |
| Statistics | `/statistics` | Carrier/plan stats (Phase 2) |
| ML Models | `/models` | Model training & evaluation (Phase 2) |

## Data Sources

Dashboard reads from:
- `../ClaimsFeatureExtractor/output/fully_paid_claims.csv`
- `../ClaimsFeatureExtractor/output/line_item_features.csv`
- `../ClaimsFeatureExtractor/output/carrier_plan_stats.csv`

**Note:** Run the Feature Extractor first to populate data.

## Dashboard Features

### Home Dashboard
- Extraction status indicator
- Total claims and line items count
- Top 10 carriers by volume
- Average payment statistics
- Quick file access

### Data Explorer
- File selector dropdown
- Paginated table view (50 rows/page)
- Column headers from CSV
- Previous/Next navigation

### Statistics (Phase 2)
- Payment rates by carrier/plan
- Variance analysis
- High-variance procedure codes
- Days to payment distributions

### ML Models (Phase 2)
- Model training interface
- Performance metrics (MAE, MAPE, R²)
- Model comparison
- Prediction testing

## Development

### Project Structure
```
ClaimsMLDashboard/
├── Components/
│   ├── Layout/
│   │   └── NavMenu.razor          # Navigation menu
│   └── Pages/
│       ├── Dashboard.razor         # Main dashboard
│       ├── DataExplorer.razor      # CSV file viewer
│       ├── Statistics.razor        # Stats page
│       └── Models.razor            # ML models page
├── wwwroot/                        # Static files
└── appsettings.json               # Configuration
```

### Customization

**Change Output Directory:**
Edit Dashboard.razor line ~135:
```csharp
var outputDir = Path.Combine(Directory.GetCurrentDirectory(), "..", "ClaimsFeatureExtractor", "output");
```

**Adjust Page Size:**
Edit DataExplorer.razor line ~75:
```csharp
private int pageSize = 50;  // Change to desired rows per page
```

## Future Enhancements

### Phase 2
- [ ] Full statistics implementation with charts
- [ ] Model training integration
- [ ] Real-time extraction progress
- [ ] Export filtered data to Excel

### Phase 3
- [ ] User authentication
- [ ] Saved filters and views
- [ ] Scheduled model retraining
- [ ] Email alerts for model performance
- [ ] API endpoints for predictions

## Troubleshooting

**"No data yet" message:**
- Run the ClaimsFeatureExtractor first
- Check that output directory exists: `ClaimsFeatureExtractor/output/`
- Verify CSV files were created

**Page doesn't update:**
- Click "Refresh" button on Dashboard
- Restart the dashboard: `Ctrl+C` then `dotnet run`

**Port already in use:**
- Change port in `Properties/launchSettings.json`
- Or use: `dotnet run --urls=http://localhost:5001`

## License
Internal VSP tool for ML analysis.
