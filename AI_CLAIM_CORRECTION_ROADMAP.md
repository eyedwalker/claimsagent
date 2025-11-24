# AI-Powered Claim Correction System - Roadmap

## 🎯 Ultimate Goal

Use ML models to analyze unpaid/partial claims, recommend corrections via AI agent UI, validate corrections, then automate with claim scrubbing rules.

---

## System Architecture

```
┌─────────────────────────────────────────────────────────────────┐
│                    CLAIM CORRECTION WORKFLOW                     │
└─────────────────────────────────────────────────────────────────┘

1. ANALYSIS PHASE
   ┌──────────────────────┐
   │  Unpaid/Partial      │
   │  Claims in DB        │
   └──────────┬───────────┘
              │
              ▼
   ┌──────────────────────┐
   │  ML Prediction       │──► Expected: Ins=$150, Pat=$20
   │  Engine              │
   └──────────┬───────────┘
              │
              ▼
   ┌──────────────────────┐
   │  Discrepancy         │──► Actual: Ins=$0, Pat=$0
   │  Detection           │──► Issue: Unpaid claim
   └──────────┬───────────┘
              │
              ▼

2. RECOMMENDATION PHASE
   ┌──────────────────────┐
   │  AI Agent analyzes:  │
   │  - Procedure codes   │
   │  - Modifiers         │
   │  - Carrier rules     │
   │  - Historical data   │
   └──────────┬───────────┘
              │
              ▼
   ┌──────────────────────┐
   │  Recommendation      │──► "Add modifier 25 to procedure 92014"
   │  Generation          │──► Confidence: 87%
   └──────────┬───────────┘
              │
              ▼

3. VALIDATION PHASE (AI Agent UI)
   ┌──────────────────────┐
   │  Human Review:       │
   │  ✓ Accept           │
   │  ✗ Reject           │
   │  ✏ Modify           │
   └──────────┬───────────┘
              │
              ▼
   ┌──────────────────────┐
   │  Apply Correction    │──► Update claim in DB
   │  to Claim            │──► Log action
   └──────────┬───────────┘
              │
              ▼

4. LEARNING PHASE
   ┌──────────────────────┐
   │  Track Outcomes:     │
   │  - Accepted?         │
   │  - Resubmitted?      │
   │  - Paid?             │
   └──────────┬───────────┘
              │
              ▼
   ┌──────────────────────┐
   │  Pattern Detection   │──► If procedure 92014 + carrier VSP
   │  & Rule Generation   │──► → Always add modifier 25
   └──────────┬───────────┘
              │
              ▼

5. AUTOMATION PHASE
   ┌──────────────────────┐
   │  Claim Scrubbing     │──► Auto-apply rules with 95%+ confidence
   │  Rules Engine        │──► Flag others for review
   └──────────────────────┘
```

---

## Phase 1: Claim Analysis Engine ⚡ START HERE

### Goal
Identify claims that need correction and predict expected payments.

### Components

#### 1.1 Unpaid/Partial Claim Detector
```csharp
// ClaimAnalyzer/UnpaidClaimDetector.cs
- Query claims with outstanding AR > 0
- Filter by aging (30, 60, 90+ days)
- Calculate "correctability score" based on:
  * Missing data completeness
  * Carrier payment history
  * Procedure code validity
```

#### 1.2 ML Prediction Service
```python
# MLModelTraining/predict_claim_payments.py
- Load trained Random Forest / XGBoost models
- Predict expected insurance payment
- Predict expected patient payment
- Calculate confidence intervals
```

#### 1.3 Discrepancy Analyzer
```csharp
// ClaimAnalyzer/DiscrepancyAnalyzer.cs
- Compare predicted vs actual payments
- Identify common issue patterns:
  * Procedure code rejections
  * Missing modifiers
  * Authorization issues
  * Timely filing
  * Incorrect patient demographics
```

**Deliverables:**
- [ ] C# service to query unpaid claims
- [ ] Python script to run ML predictions
- [ ] Discrepancy detection algorithm
- [ ] Database view: `vw_ClaimsNeedingCorrection`

---

## Phase 2: AI Recommendation System 🤖

### Goal
Generate specific, actionable recommendations for claim corrections.

### Components

#### 2.1 Issue Pattern Classifier
```python
# AIRecommendations/issue_classifier.py
Issue Types:
- MISSING_MODIFIER
- INVALID_PROCEDURE_CODE
- INCORRECT_DIAGNOSIS_CODE
- MISSING_AUTHORIZATION
- TIMELY_FILING_ISSUE
- DEMOGRAPHICS_MISMATCH
```

#### 2.2 Recommendation Generator
```csharp
// AIRecommendations/RecommendationEngine.cs

For each issue type, suggest:
1. Specific field changes
2. Confidence score (0-100%)
3. Supporting evidence from historical data
4. Expected payment if corrected
```

#### 2.3 Historical Success Lookup
```sql
-- Find similar corrections that worked
SELECT TOP 10
    OriginalProcedure,
    CorrectedProcedure,
    AddedModifier,
    CarrierName,
    SuccessRate = COUNT(CASE WHEN Paid = 1 THEN 1 END) * 1.0 / COUNT(*)
FROM ClaimCorrections
WHERE IssueType = @IssueType
GROUP BY OriginalProcedure, CorrectedProcedure, AddedModifier, CarrierName
ORDER BY SuccessRate DESC
```

**Deliverables:**
- [ ] Issue classification model
- [ ] Recommendation generation engine
- [ ] Historical correction database
- [ ] API endpoint: `POST /api/recommendations/generate`

---

## Phase 3: AI Agent UI 🎨 CRITICAL

### Goal
Interactive interface for reviewing, approving, and applying claim corrections.

### Features

#### 3.1 Claim Review Dashboard
```
┌─────────────────────────────────────────────────────────────┐
│  Claims Needing Correction (234 claims)                     │
├─────────────────────────────────────────────────────────────┤
│                                                               │
│  Filters:  [All Carriers ▼] [All Issues ▼] [90+ Days ▼]   │
│  Sort by:  [Confidence ▼]                                    │
│                                                               │
│  ┌─────────────────────────────────────────────────────┐   │
│  │ Claim #31234567                     VSP | 92 days old │   │
│  │ ─────────────────────────────────────────────────────│   │
│  │ Patient: John Doe (M, 45)        Service: 10/15/2024 │   │
│  │ Procedure: 92014 (Exam)                               │   │
│  │                                                         │   │
│  │ ⚠️  ISSUE: Missing Modifier                            │   │
│  │ 💰 Expected Payment: $150  |  Actual: $0               │   │
│  │                                                         │   │
│  │ 🤖 AI Recommendation (Confidence: 89%)                 │   │
│  │ ┌───────────────────────────────────────────────────┐ │   │
│  │ │ Add modifier "25" to procedure 92014              │ │   │
│  │ │                                                     │ │   │
│  │ │ Reasoning:                                         │ │   │
│  │ │ • 87% of similar VSP claims require modifier 25   │ │   │
│  │ │ • Procedure done same day as 92250 (photo)        │ │   │
│  │ │ • Carrier rules require modifier for multiple     │ │   │
│  │ │   procedures on same service date                 │ │   │
│  │ └───────────────────────────────────────────────────┘ │   │
│  │                                                         │   │
│  │ [✓ Accept] [✗ Reject] [✏ Modify] [→ Next]            │   │
│  └─────────────────────────────────────────────────────┘   │
│                                                               │
│  Stats:  Reviewed: 45 | Accepted: 38 | Success Rate: 84%   │
└─────────────────────────────────────────────────────────────┘
```

#### 3.2 Side-by-Side Comparison
- Before/After claim details
- Highlight changed fields
- Show payment prediction impact

#### 3.3 Batch Operations
- Review multiple similar corrections at once
- "Accept all with 95%+ confidence"
- Bulk apply rules

#### 3.4 Audit Trail
- Who reviewed
- What changed
- When applied
- Outcome tracking

**Technology Stack:**
- **Frontend:** Blazor Server (integrate with ClaimsMLDashboard)
- **Backend:** ASP.NET Core Web API
- **Database:** SQL Server (new tables for recommendations)

**Deliverables:**
- [ ] Blazor page: `/ClaimCorrections`
- [ ] API endpoints for recommendations CRUD
- [ ] Database tables: `ClaimRecommendations`, `CorrectionActions`, `CorrectionOutcomes`
- [ ] Real-time notification system

---

## Phase 4: Claim Correction Execution Engine ⚙️

### Goal
Actually apply approved corrections to claims in the database.

### Components

#### 4.1 Correction Applier
```csharp
// ClaimCorrections/CorrectionApplier.cs

public async Task<CorrectionResult> ApplyCorrectionAsync(
    int claimId,
    ClaimRecommendation recommendation,
    string approvedBy)
{
    // 1. Validate correction is still valid
    // 2. Create backup of original claim
    // 3. Apply changes to claim tables
    // 4. Log correction in audit table
    // 5. Mark for resubmission if needed
    // 6. Return result
}
```

#### 4.2 Rollback System
- Ability to undo corrections
- Keep 30-day history
- Automatic rollback if claim gets denied again

#### 4.3 Resubmission Queue
- Integrate with clearinghouse
- Track resubmission status
- Monitor payment outcomes

**Deliverables:**
- [ ] Correction application engine
- [ ] Rollback functionality
- [ ] Resubmission tracking
- [ ] API endpoint: `POST /api/corrections/apply`

---

## Phase 5: Learning & Rule Generation System 🧠

### Goal
Convert successful human corrections into automated rules.

### Components

#### 5.1 Pattern Miner
```python
# RuleLearning/pattern_miner.py

Analyze accepted corrections:
- Group by issue type + carrier
- Find patterns with 95%+ success rate
- Confidence thresholds
- Exception handling
```

#### 5.2 Rule Proposal System
```
Rule Candidate #47
─────────────────
IF:
  - Carrier = VSP
  - Procedure = 92014
  - Same day as procedure in [92250, 92225]
  - No modifier currently present
THEN:
  - Add modifier "25"

Evidence:
  - 156 successful applications
  - 95.2% success rate
  - Average payment increase: $45
  - 0 denials after correction

Status: Ready for Automation
[✓ Approve for Auto-Apply] [🔍 Review More]
```

#### 5.3 A/B Testing for Rules
- Test new rules on 10% of matching claims
- Monitor success rates
- Gradual rollout

**Deliverables:**
- [ ] Pattern mining algorithm
- [ ] Rule generation engine
- [ ] Rule approval UI
- [ ] A/B testing framework

---

## Phase 6: Automated Claim Scrubbing Engine 🤖⚡

### Goal
Automatically apply high-confidence corrections without human review.

### Components

#### 6.1 Pre-Submission Scrubber
```csharp
// ClaimScrubbing/PreSubmissionScrubber.cs

Run BEFORE claim submission:
- Check all active rules
- Apply corrections automatically
- Flag ambiguous cases for review
```

#### 6.2 Post-Submission Analyzer
```csharp
// ClaimScrubbing/PostSubmissionAnalyzer.cs

Run AFTER claim is submitted:
- Detect rejection patterns
- Queue for correction
- Learn from denials
```

#### 6.3 Rule Confidence Manager
- Track rule performance over time
- Adjust confidence thresholds
- Disable underperforming rules

#### 6.4 Override System
- Allow manual rule exceptions
- Office-specific rules
- Carrier contract variations

**Deliverables:**
- [ ] Automated scrubbing engine
- [ ] Rule execution framework
- [ ] Performance monitoring dashboard
- [ ] Override management UI

---

## Database Schema Changes

### New Tables

```sql
-- Store AI-generated recommendations
CREATE TABLE ClaimRecommendations (
    RecommendationId INT PRIMARY KEY IDENTITY,
    ClaimId INT NOT NULL,
    LineItemId INT NULL,
    IssueType VARCHAR(50),
    RecommendedAction NVARCHAR(MAX), -- JSON
    Confidence DECIMAL(5,2),
    ExpectedPaymentIncrease DECIMAL(10,2),
    GeneratedDate DATETIME DEFAULT GETDATE(),
    Status VARCHAR(20), -- Pending, Accepted, Rejected, Applied
    ReviewedBy VARCHAR(100),
    ReviewedDate DATETIME,
    FOREIGN KEY (ClaimId) REFERENCES BillingClaim(ClaimId)
);

-- Track applied corrections
CREATE TABLE CorrectionActions (
    CorrectionId INT PRIMARY KEY IDENTITY,
    RecommendationId INT,
    ClaimId INT NOT NULL,
    OriginalValues NVARCHAR(MAX), -- JSON
    CorrectedValues NVARCHAR(MAX), -- JSON
    AppliedBy VARCHAR(100),
    AppliedDate DATETIME DEFAULT GETDATE(),
    RollbackDate DATETIME NULL,
    FOREIGN KEY (RecommendationId) REFERENCES ClaimRecommendations(RecommendationId)
);

-- Track outcomes
CREATE TABLE CorrectionOutcomes (
    OutcomeId INT PRIMARY KEY IDENTITY,
    CorrectionId INT NOT NULL,
    ResubmittedDate DATETIME,
    PaymentReceivedDate DATETIME,
    ActualPaymentReceived DECIMAL(10,2),
    WasSuccessful BIT,
    DenialReason VARCHAR(500),
    FOREIGN KEY (CorrectionId) REFERENCES CorrectionActions(CorrectionId)
);

-- Store automated rules
CREATE TABLE ClaimScrubbingRules (
    RuleId INT PRIMARY KEY IDENTITY,
    RuleName VARCHAR(200),
    IssueType VARCHAR(50),
    Conditions NVARCHAR(MAX), -- JSON
    Actions NVARCHAR(MAX), -- JSON
    Confidence DECIMAL(5,2),
    IsActive BIT DEFAULT 1,
    AutoApply BIT DEFAULT 0,
    SuccessCount INT DEFAULT 0,
    FailureCount INT DEFAULT 0,
    CreatedDate DATETIME DEFAULT GETDATE(),
    LastModifiedDate DATETIME
);

-- Track rule applications
CREATE TABLE RuleApplicationLog (
    LogId INT PRIMARY KEY IDENTITY,
    RuleId INT NOT NULL,
    ClaimId INT NOT NULL,
    AppliedDate DATETIME DEFAULT GETDATE(),
    WasAutomatic BIT,
    Outcome VARCHAR(20), -- Success, Failed, Pending
    FOREIGN KEY (RuleId) REFERENCES ClaimScrubbingRules(RuleId)
);
```

---

## Implementation Timeline

### Week 1-2: Foundation
- [x] ✅ Extract ML training data (DONE)
- [x] ✅ Train payment prediction models (DONE)
- [ ] Build unpaid claim detector
- [ ] Create ML prediction service
- [ ] Set up database tables

### Week 3-4: Core Intelligence
- [ ] Implement discrepancy analyzer
- [ ] Build issue classifier
- [ ] Create recommendation generator
- [ ] Historical success lookup

### Week 5-6: AI Agent UI
- [ ] Design Blazor UI mockups
- [ ] Build claim review dashboard
- [ ] Implement recommendation display
- [ ] Add approval workflow

### Week 7-8: Execution
- [ ] Build correction applier
- [ ] Create rollback system
- [ ] Integrate resubmission tracking
- [ ] End-to-end testing

### Week 9-10: Learning & Automation
- [ ] Pattern mining algorithm
- [ ] Rule generation
- [ ] A/B testing framework
- [ ] Automated scrubbing engine

### Week 11-12: Refinement & Launch
- [ ] Performance monitoring
- [ ] Documentation
- [ ] User training
- [ ] Phased rollout

---

## Success Metrics

### Phase-by-Phase KPIs

**Phase 1-2: Discovery**
- ✅ Claims analyzed per day: 1,000+
- ✅ Prediction accuracy: 64% (ACHIEVED)
- 🎯 Issues identified: 500+ per week

**Phase 3: AI Agent**
- 🎯 Review time per claim: <2 minutes
- 🎯 Recommendation acceptance rate: 80%+
- 🎯 User satisfaction: 4/5 stars

**Phase 4-5: Learning**
- 🎯 Correction success rate: 85%+
- 🎯 Average payment increase: $50+
- 🎯 Rules generated: 50+ actionable rules

**Phase 6: Automation**
- 🎯 Auto-correction rate: 60% of claims
- 🎯 False positive rate: <5%
- 🎯 Time saved: 20 hours/week

---

## Next Immediate Steps 🚀

### Priority 1: Build Unpaid Claim Analyzer
1. Create SQL query for unpaid/partial claims
2. Integrate with trained ML models
3. Calculate prediction discrepancies

### Priority 2: Design AI Agent UI
1. Mockup the review interface
2. Define user workflows
3. Plan API endpoints

### Priority 3: Set Up Database
1. Create new tables
2. Add indexes for performance
3. Set up audit logging

**Ready to start? Say "yes" and I'll begin building the Unpaid Claim Analyzer!** 🎯
