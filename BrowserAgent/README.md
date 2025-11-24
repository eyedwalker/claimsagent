# 🤖 Eyefinity Claims Browser Agent

AI-powered browser automation that analyzes claims in real-time and suggests corrections.

## 🎯 What It Does

1. **Logs into Eyefinity** - Automated browser control
2. **Navigates to claims** - Finds specific claims by number
3. **Extracts all data** - Pulls patient, insurance, line items, history
4. **AI Analysis** - Uses ML models to predict expected payments
5. **Suggests changes** - Provides specific field-level recommendations
6. **Auto-apply** (optional) - Can update claims automatically

---

## 🚀 Quick Start

### Install Dependencies

```bash
cd BrowserAgent
pip install -r requirements.txt
```

### Install Chrome Driver

```bash
# Mac
brew install --cask chromedriver

# Or use webdriver-manager (automatic)
pip install webdriver-manager
```

### Start ML Service

```bash
cd ../MLModelTraining
python ml_prediction_service.py
```

### Run Agent

```bash
python claim_browser_agent.py
```

---

## 📊 Agent Workflow

```
┌─────────────────┐
│ User enters     │
│ claim number    │
└────────┬────────┘
         │
         ▼
┌─────────────────┐
│ Agent logs into │
│ Eyefinity       │
└────────┬────────┘
         │
         ▼
┌─────────────────┐
│ Navigates to    │
│ claim detail    │
└────────┬────────┘
         │
         ▼
┌─────────────────┐
│ Extracts data:  │
│ • Header info   │
│ • Patient data  │
│ • Line items    │
│ • Status history│
└────────┬────────┘
         │
         ▼
┌─────────────────┐
│ Sends to ML     │
│ service for     │
│ prediction      │
└────────┬────────┘
         │
         ▼
┌─────────────────┐
│ Analyzes gaps   │
│ • Actual vs     │
│   predicted     │
│ • Issue type    │
│ • Confidence    │
└────────┬────────┘
         │
         ▼
┌─────────────────┐
│ Generates       │
│ recommendations │
│ with reasoning  │
└────────┬────────┘
         │
         ▼
┌─────────────────┐
│ Displays to user│
│ Apply? (y/n)    │
└────────┬────────┘
         │
         ▼
┌─────────────────┐
│ Updates claim   │
│ in browser      │
└─────────────────┘
```

---

## 💡 Example Session

```
================================================================================
  EYEFINITY CLAIMS BROWSER AGENT
================================================================================

Username: user@example.com
Password: ********
✓ Successfully logged in to Eyefinity

Enter Claim Number to analyze: 6638786

✓ Navigated to claim #6638786

📊 Extracting claim data...
✓ Extracted data for claim #6638786

🤖 Running AI analysis...
✓ Generated 2 recommendations

================================================================================
  AI CLAIM ANALYSIS RESULTS
================================================================================

Claim: 6638786
Patient: PATIENT DASHBOARD
Carrier: EYEMED
Status: Billed
Outstanding: $463.00

🤖 Found 2 recommendations:

🟡 Recommendation #1: MISSING_MODIFIER
   Field: Modifiers
   Current: 
   Suggested: Suggest: 25 (Significant, separately identifiable E/M service)
   Reason: Procedure typically requires modifier for full reimbursement
   Expected Increase: $150.00
   Confidence: 85%

🔵 Recommendation #2: PATIENT_BALANCE_DUE
   Field: Patient Statement
   Current: $0.00
   Suggested: Send statement for $313.00
   Reason: Patient has outstanding balance
   Expected Increase: $313.00
   Confidence: 90%

================================================================================

Would you like to apply recommendations? (y/n): y

🔄 Ready to apply recommendations...

MISSING_MODIFIER: Procedure typically requires modifier for full reimbursement
   Change Modifiers to: Suggest: 25 (Significant, separately identifiable E/M service)
   Apply this change? (y/n/skip): y
   ✓ Applied

PATIENT_BALANCE_DUE: Patient has outstanding balance
   Change Patient Statement to: Send statement for $313.00
   Apply this change? (y/n/skip): y
   ✓ Applied

✓ Analysis complete!
```

---

## 🔧 Configuration

### Customize Element Selectors

The agent uses element IDs to extract data. If Eyefinity UI changes, update selectors in `claim_browser_agent.py`:

```python
claim_data['ClaimNumber'] = self._get_text_by_id('claimNumber')
claim_data['PatientName'] = self._get_text_by_id('patientName')
# ... etc
```

### Adjust Issue Classification

Modify `_classify_issue()` method to add custom rules:

```python
def _classify_issue(self, claim_data, ins_gap, pat_gap):
    # Your custom logic here
    if your_condition:
        return 'YOUR_ISSUE_TYPE'
```

### Add New Recommendation Types

Extend `_generate_recommendations()` method:

```python
if issue_type == 'YOUR_NEW_TYPE':
    recommendations.append({
        'Field': 'FieldName',
        'IssueType': 'YOUR_NEW_TYPE',
        'CurrentValue': current_value,
        'SuggestedValue': suggested_value,
        'Reason': 'Explanation',
        'ExpectedIncrease': amount,
        'Confidence': 0.85,
        'Priority': 'High'
    })
```

---

## 🎨 Integration Options

### Option 1: Standalone CLI (Current)

Run as interactive command-line tool.

```bash
python claim_browser_agent.py
```

### Option 2: Batch Processing

Process multiple claims from CSV:

```python
from claim_browser_agent import EyefinityClaimAgent

agent = EyefinityClaimAgent()
agent.login(username, password)

# Read claims from CSV
import pandas as pd
claims = pd.read_csv('claims_to_review.csv')

for claim_number in claims['ClaimNumber']:
    agent.navigate_to_claim(claim_number)
    claim_data = agent.extract_claim_data()
    analysis = agent.analyze_claim(claim_data)
    agent.display_recommendations(analysis)
```

### Option 3: API Service

Wrap in Flask API:

```python
from flask import Flask, request, jsonify
from claim_browser_agent import EyefinityClaimAgent

app = Flask(__name__)
agent = EyefinityClaimAgent()

@app.route('/api/analyze_claim', methods=['POST'])
def analyze_claim():
    claim_number = request.json['claim_number']
    
    agent.navigate_to_claim(claim_number)
    claim_data = agent.extract_claim_data()
    analysis = agent.analyze_claim(claim_data)
    
    return jsonify(analysis)

app.run(port=5001)
```

### Option 4: Browser Extension

Create Chrome extension that adds "Analyze with AI" button to Eyefinity:

```javascript
// content_script.js
document.getElementById('analyzeButton').addEventListener('click', () => {
  const claimNumber = document.getElementById('claimNumber').value;
  
  fetch('http://localhost:5001/api/analyze_claim', {
    method: 'POST',
    body: JSON.stringify({ claim_number: claimNumber })
  })
  .then(res => res.json())
  .then(analysis => displayRecommendations(analysis));
});
```

---

## 🔒 Security Notes

1. **Credentials** - Never hardcode passwords. Use environment variables:

```python
import os
username = os.getenv('EYEFINITY_USER')
password = os.getenv('EYEFINITY_PASS')
```

2. **Session Management** - Agent keeps browser open. Close properly:

```python
try:
    # ... work ...
finally:
    agent.close()
```

3. **Access Control** - Ensure agent runs with appropriate user permissions.

---

## 🐛 Troubleshooting

### Issue: "Element not found"

**Solution:** Eyefinity UI may have changed. Update element selectors:

```python
# Use browser dev tools to find new ID
self.driver.find_element(By.ID, "newElementId")
```

### Issue: "Timeout waiting for element"

**Solution:** Increase wait time or add explicit waits:

```python
self.wait = WebDriverWait(self.driver, 30)  # Increase from 10
```

### Issue: "ML service unavailable"

**Solution:** Start the Python ML service first:

```bash
cd MLModelTraining
python ml_prediction_service.py
```

### Issue: Chrome driver version mismatch

**Solution:** Update Chrome and chromedriver:

```bash
brew upgrade --cask chromedriver
```

Or use webdriver-manager for automatic updates:

```python
from webdriver_manager.chrome import ChromeDriverManager
from selenium.webdriver.chrome.service import Service

service = Service(ChromeDriverManager().install())
driver = webdriver.Chrome(service=service)
```

---

## 📈 Performance Optimization

### Headless Mode

Run without visible browser (faster):

```python
agent = EyefinityClaimAgent(headless=True)
```

### Parallel Processing

Process multiple claims simultaneously:

```python
from concurrent.futures import ThreadPoolExecutor

def process_claim(claim_number):
    agent = EyefinityClaimAgent(headless=True)
    # ... process ...
    agent.close()

with ThreadPoolExecutor(max_workers=5) as executor:
    executor.map(process_claim, claim_numbers)
```

### Caching

Cache ML predictions to avoid redundant calls:

```python
from functools import lru_cache

@lru_cache(maxsize=1000)
def get_prediction(carrier, procedure, age):
    # ... call ML service ...
```

---

## 🎯 Recommendation Types

| Issue Type | Field Changed | Typical Fix | Expected Impact |
|------------|---------------|-------------|-----------------|
| **MISSING_MODIFIER** | Modifiers | Add 25, EP, etc. | +$50-$200 |
| **INCORRECT_BILLING_CODE** | ProcedureCode | Use alternative code | +$100-$500 |
| **CLAIM_NOT_SUBMITTED** | ClaimStatus | Submit to carrier | Full payment |
| **UNDERPAYMENT** | Follow-up | File appeal | +$50-$300 |
| **PATIENT_BALANCE_DUE** | Patient Statement | Send bill | +$20-$500 |
| **TIMELY_FILING** | Priority | Urgent submit | Save claim |

---

## 🔮 Future Enhancements

### Phase 1 (Current)
- ✅ Extract claim data
- ✅ AI analysis
- ✅ Suggest changes

### Phase 2 (Next)
- ⏳ Auto-apply changes
- ⏳ Batch processing
- ⏳ Scheduled runs

### Phase 3 (Future)
- ⬜ Real-time monitoring
- ⬜ Email alerts
- ⬜ Mobile notifications
- ⬜ Dashboard reporting

### Phase 4 (Advanced)
- ⬜ Natural language queries
- ⬜ Voice commands
- ⬜ Predictive analytics
- ⬜ Automatic claim creation

---

## 📚 API Reference

### Class: `EyefinityClaimAgent`

#### Methods

**`__init__(headless=False, ml_service_url="http://localhost:5000")`**
- Initialize agent with Chrome browser

**`login(username, password) -> bool`**
- Login to Eyefinity
- Returns: Success status

**`navigate_to_claim(claim_number) -> bool`**
- Navigate to specific claim
- Returns: Success status

**`extract_claim_data() -> Dict`**
- Extract all claim data from current page
- Returns: Dictionary with claim details

**`analyze_claim(claim_data) -> Dict`**
- Send to ML service and generate recommendations
- Returns: Analysis results with recommendations

**`display_recommendations(analysis_result)`**
- Print formatted recommendations to console

**`apply_recommendations(recommendations) -> bool`**
- Interactively apply changes to claim
- Returns: Success status

**`close()`**
- Close browser and cleanup

---

## 🤝 Contributing

To add new features:

1. Fork the code
2. Add your enhancement
3. Test thoroughly
4. Document in README
5. Submit pull request

---

## 📞 Support

- **Technical Issues**: Check Troubleshooting section
- **Feature Requests**: Document use case and expected behavior
- **Bug Reports**: Include error messages and screenshots

---

## 📄 License

Internal use only - VSP Claims Processing

---

**Ready to use! Start with:**

```bash
pip install -r requirements.txt
python claim_browser_agent.py
```

🚀 **The agent will guide you through the rest!**
