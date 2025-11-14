# Dashboard Implementation Plan
## Step-by-Step Feature Development

**Started:** Nov 14, 2025  
**Status:** In Progress

---

## ✅ COMPLETED

### Infrastructure
- [x] Blazor Web App created
- [x] Basic navigation menu
- [x] Dashboard page skeleton
- [x] Data Explorer with pagination
- [x] Statistics page placeholder
- [x] Models page placeholder

### Optimization
- [x] Extractor timeout settings
- [x] Reduced to 6 months, 100K claims max
- [x] Configurable command timeout (600s)
- [x] Batch size configuration

---

## 🚧 IN PROGRESS

### STEP 1: Real-Time Extraction Monitor
**Goal:** Show live extraction progress

**Features:**
- [ ] Progress bar with % complete
- [ ] Current batch being processed
- [ ] Estimated time remaining
- [ ] Real-time row count updates
- [ ] Console log viewer in dashboard

**Files to Create:**
- `Components/Pages/ExtractionMonitor.razor`
- `Services/ExtractionStatusService.cs`

---

## ⏳ PLANNED

### STEP 2: Data Quality Dashboard
**Features:**
- [ ] Missing procedure codes % chart
- [ ] High variance claims count
- [ ] Future date detection alerts
- [ ] Null value statistics
- [ ] Data completeness scorecard

### STEP 3: Charts & Visualizations  
**Library:** Chart.js via Blazor wrapper
**Charts:**
- [ ] Payment variance histogram
- [ ] Top carriers bar chart
- [ ] Monthly claim trends line chart
- [ ] Procedure code pie chart
- [ ] Days to payment box plot

### STEP 4: Carrier Deep Dive
**Features:**
- [ ] Click carrier to drill down
- [ ] Payment history timeline
- [ ] Variance trends
- [ ] Common procedure codes
- [ ] Average days to payment

### STEP 5: Quick Search & Filter
**Features:**
- [ ] Search claims by ID
- [ ] Filter by carrier
- [ ] Filter by date range
- [ ] Filter by procedure code
- [ ] Export filtered results

### STEP 6: File Management
**Features:**
- [ ] Download CSV files
- [ ] Delete old extractions
- [ ] Archive feature
- [ ] File comparison
- [ ] Extraction history log

---

## 📦 PHASE 2: ML MODELS (Week 3-4)

### STEP 7: Python ML Service
- [ ] Flask/FastAPI service
- [ ] REST API endpoints
- [ ] Model training pipeline
- [ ] Feature engineering

### STEP 8: Model Training UI
- [ ] Carrier/plan selector
- [ ] Model type dropdown
- [ ] Feature selection
- [ ] Train/test split slider
- [ ] Start training button

### STEP 9: Performance Dashboard
- [ ] Model metrics table
- [ ] Prediction vs Actual chart
- [ ] Error distribution
- [ ] Feature importance

### STEP 10: Prediction Testing
- [ ] Manual input form
- [ ] Batch upload CSV
- [ ] Results display
- [ ] Confidence intervals

---

## 🗓️ TIMELINE

**Week 1 (Current):**
- Steps 1-3: Monitor, Quality, Charts

**Week 2:**
- Steps 4-6: Deep Dive, Search, Files

**Week 3:**
- Steps 7-8: ML Service, Training UI

**Week 4:**
- Steps 9-10: Performance, Testing

---

## 🎯 SUCCESS CRITERIA

### Phase 1 (Dashboard)
- ✅ All CSV files viewable
- ⏳ Real-time extraction monitoring
- ⏳ 5+ interactive charts
- ⏳ Carrier drill-down capability
- ⏳ Search & filter working

### Phase 2 (ML)
- ⏳ Models training successfully
- ⏳ MAE < $50 for insurance payments
- ⏳ Prediction API working
- ⏳ Batch predictions functional

---

## 📝 NOTES

### Decisions Made
- Using 6 months data (not 18) for faster extraction
- Max 100K claims for initial testing
- 10-minute timeout for large queries
- Bootstrap for UI (no custom CSS frameworks)

### Challenges Encountered
- Initial 18-month query timed out (282M transactions)
- Needed to add TOP N limit
- ChargeAmount field location unclear (fixed)

### Next Actions
1. Implement real-time extraction monitor
2. Add Chart.js for visualizations
3. Build carrier deep dive
4. Create search/filter UI

---

## 🔗 RELATED FILES

- `/ClaimsMLDashboard/` - Dashboard application
- `/ClaimsFeatureExtractor/` - Data extraction tool
- `/CLAIMS_PAYMENT_PREDICTION_PLAN.md` - Overall ML plan
- `/DATA_EXPLORATION_FINDINGS.md` - Database insights
