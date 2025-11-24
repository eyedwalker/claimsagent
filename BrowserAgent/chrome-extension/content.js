// Content script that runs on Eyefinity pages
console.log('🤖 AI Claims Assistant loaded');

const ML_SERVICE_URL = 'http://localhost:5000';
const DASHBOARD_URL = 'http://localhost:5002';

// Store intercepted API data
let interceptedClaimData = null;

// Inject interceptor into page's main world (not isolated content script world)
// Load from file to bypass CSP restrictions
const script = document.createElement('script');
script.src = chrome.runtime.getURL('injector.js');
script.onload = function() {
    this.remove();
    console.log('✓ Injector script loaded');
};
(document.head || document.documentElement).appendChild(script);

// Listen for intercepted data from page context
window.addEventListener('claimDataIntercepted', function(event) {
    console.log('🎣 Content script received intercepted data:', event.detail);
    interceptedClaimData = event.detail;
});

// Wait for page to load
if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
} else {
    init();
}

function init() {
    console.log('AI Claims Assistant initializing...');
    console.log('Current URL:', window.location.href);
    
    // Wait a bit for page to fully load
    setTimeout(() => {
        console.log('Checking for claim page...');
        
        // Always inject button on Eyefinity pages - it will show when clicked
        injectAnalyzeButton();
        
        // Watch for navigation changes (SPA)
        observePageChanges();
    }, 1000);
}

function isClaimDetailPage() {
    // Check if URL contains billing or claim management
    const url = window.location.href.toLowerCase();
    const hasRelevantPath = url.includes('/billing') || 
                           url.includes('claim') || 
                           url.includes('epm');
    
    console.log('Is claim page?', hasRelevantPath);
    return hasRelevantPath;
}

function injectAnalyzeButton() {
    // Don't inject if button already exists
    if (document.getElementById('aiAnalyzeButton')) return;
    
    // Create floating panel (fixed position, draggable)
    const panel = document.createElement('div');
    panel.id = 'aiFloatingPanel';
    panel.style.cssText = `
        position: fixed;
        bottom: 20px;
        right: 20px;
        background: white;
        border: 2px solid #667eea;
        border-radius: 12px;
        padding: 16px;
        box-shadow: 0 4px 12px rgba(102, 126, 234, 0.2);
        z-index: 10000;
        display: flex;
        flex-direction: column;
        gap: 10px;
        min-width: 250px;
        cursor: move;
    `;
    
    // Make panel draggable
    let isDragging = false;
    let currentX;
    let currentY;
    let initialX;
    let initialY;
    
    panel.addEventListener('mousedown', (e) => {
        if (e.target.tagName !== 'INPUT' && e.target.tagName !== 'BUTTON') {
            isDragging = true;
            initialX = e.clientX - panel.offsetLeft;
            initialY = e.clientY - panel.offsetTop;
            panel.style.cursor = 'grabbing';
        }
    });
    
    document.addEventListener('mousemove', (e) => {
        if (isDragging) {
            e.preventDefault();
            currentX = e.clientX - initialX;
            currentY = e.clientY - initialY;
            panel.style.left = currentX + 'px';
            panel.style.top = currentY + 'px';
            panel.style.right = 'auto';
            panel.style.bottom = 'auto';
        }
    });
    
    document.addEventListener('mouseup', () => {
        if (isDragging) {
            isDragging = false;
            panel.style.cursor = 'move';
        }
    });
    
    // Title bar with minimize button
    const titleBar = document.createElement('div');
    titleBar.style.cssText = `
        display: flex;
        justify-content: space-between;
        align-items: center;
        cursor: move;
    `;
    
    const title = document.createElement('div');
    title.style.cssText = `
        font-weight: 600;
        color: #667eea;
        font-size: 14px;
        display: flex;
        align-items: center;
        gap: 6px;
    `;
    title.innerHTML = '🤖 AI Assistant';
    
    // Minimize button
    const minimizeBtn = document.createElement('button');
    minimizeBtn.innerHTML = '−';
    minimizeBtn.style.cssText = `
        background: none;
        border: none;
        color: #667eea;
        font-size: 20px;
        cursor: pointer;
        padding: 0;
        width: 24px;
        height: 24px;
        line-height: 20px;
    `;
    
    let isMinimized = false;
    minimizeBtn.addEventListener('click', () => {
        isMinimized = !isMinimized;
        if (isMinimized) {
            inputContainer.style.display = 'none';
            button.style.display = 'none';
            minimizeBtn.innerHTML = '+';
            panel.style.minWidth = 'auto';
        } else {
            inputContainer.style.display = 'flex';
            button.style.display = 'flex';
            minimizeBtn.innerHTML = '−';
            panel.style.minWidth = '250px';
        }
    });
    
    titleBar.appendChild(title);
    titleBar.appendChild(minimizeBtn);
    
    // Input container
    const inputContainer = document.createElement('div');
    inputContainer.style.cssText = `
        display: flex;
        flex-direction: column;
        gap: 6px;
    `;
    
    // Label
    const label = document.createElement('label');
    label.textContent = 'Claim ID:';
    label.style.cssText = `
        font-size: 12px;
        color: #666;
        font-weight: 500;
    `;
    
    // Input field
    const input = document.createElement('input');
    input.id = 'aiClaimIdInput';
    input.type = 'text';
    input.placeholder = 'e.g., 6638955';
    input.style.cssText = `
        padding: 10px 12px;
        border: 2px solid #e0e0e0;
        border-radius: 6px;
        font-size: 14px;
        transition: all 0.3s ease;
        font-family: monospace;
    `;
    
    input.addEventListener('focus', () => {
        input.style.borderColor = '#667eea';
        input.style.outline = 'none';
    });
    
    input.addEventListener('blur', () => {
        input.style.borderColor = '#e0e0e0';
    });
    
    input.addEventListener('keypress', (e) => {
        if (e.key === 'Enter') {
            analyzeClaim();
        }
    });
    
    // Analyze button
    const button = document.createElement('button');
    button.id = 'aiAnalyzeButton';
    button.innerHTML = `
        <span class="ai-icon">🤖</span>
        <span class="ai-text">Analyze Claim</span>
        <span class="ai-loader" style="display:none;">⏳</span>
    `;
    button.style.cssText = `
        background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
        color: white;
        border: none;
        padding: 10px 16px;
        border-radius: 6px;
        cursor: pointer;
        font-weight: 600;
        font-size: 14px;
        transition: all 0.3s ease;
        display: flex;
        align-items: center;
        justify-content: center;
        gap: 6px;
    `;
    
    button.addEventListener('mouseenter', () => {
        button.style.transform = 'translateY(-2px)';
        button.style.boxShadow = '0 4px 12px rgba(102, 126, 234, 0.4)';
    });
    
    button.addEventListener('mouseleave', () => {
        button.style.transform = 'translateY(0)';
        button.style.boxShadow = 'none';
    });
    
    button.addEventListener('click', analyzeClaim);
    
    inputContainer.appendChild(label);
    inputContainer.appendChild(input);
    
    panel.appendChild(titleBar);
    panel.appendChild(inputContainer);
    panel.appendChild(button);
    
    document.body.appendChild(panel);
    console.log('✓ AI Floating panel injected (draggable, minimizable)');
}

function findActionsArea() {
    console.log('Finding actions area...');
    
    // Try multiple selectors to find the right place to inject
    const selectors = [
        '.claim-actions',
        '.action-buttons',
        '#actionButtons',
        '[class*="action"]',
        '.button-group',
        'header',
        '.header',
        '.page-header',
        '.toolbar'
    ];
    
    for (const selector of selectors) {
        const element = document.querySelector(selector);
        if (element) {
            console.log('Found injection point:', selector);
            return element;
        }
    }
    
    // Fallback: create a floating button container
    console.log('No specific location found, creating floating button');
    const container = document.createElement('div');
    container.className = 'ai-floating-container';
    container.style.cssText = `
        position: fixed;
        top: 80px;
        right: 20px;
        z-index: 9999;
    `;
    document.body.appendChild(container);
    return container;
}

async function analyzeClaim() {
    const button = document.getElementById('aiAnalyzeButton');
    
    // Show loading state
    button.querySelector('.ai-text').textContent = 'Analyzing...';
    button.querySelector('.ai-loader').style.display = 'inline';
    button.disabled = true;
    
    try {
        // Extract claim data from page
        const claimData = await extractClaimData();
        console.log('📋 EXTRACTED CLAIM DATA:', claimData);
        console.log('📋 Data Quality Check:', {
            hasClaimNumber: !!claimData.claimNumber,
            hasCarrier: !!claimData.carrier,
            hasProcedureCode: claimData.lineItems?.length > 0,
            lineItemCount: claimData.lineItems?.length || 0
        });
        
        // Show debug panel with extracted data
        showDebugPanel(claimData);
        
        // Get AI recommendations
        const recommendations = await getRecommendations(claimData);
        console.log('🤖 ML RECOMMENDATIONS:', recommendations);
        
        // Display recommendations
        displayRecommendations(recommendations, claimData);
        
        // Save to dashboard
        await saveToDashboard(claimData, recommendations);
        
        // Send message to background script
        chrome.runtime.sendMessage({
            type: 'ANALYSIS_COMPLETE',
            claimNumber: claimData.claimNumber
        });
        
    } catch (error) {
        console.error('❌ Analysis error:', error);
        showError('Failed to analyze claim. Please try again.');
    } finally {
        // Reset button
        button.querySelector('.ai-text').textContent = 'Analyze with AI';
        button.querySelector('.ai-loader').style.display = 'none';
        button.disabled = false;
    }
}

function scanPageForClaimData() {
    // Scan the entire page for common claim-related text patterns
    console.log('\n🔍 SCANNING PAGE FOR CLAIM DATA...\n');
    
    // Report intercepted API data
    const apiData = interceptedClaimData || window.__claimApiData__;
    if (apiData && apiData.data) {
        console.log('✅ API DATA INTERCEPTED!');
        console.log(`  URL: ${apiData.url}`);
        console.log(`  Time: ${apiData.timestamp}`);
        console.log(`  Data keys:`, Object.keys(apiData.data));
        console.log('  Claim ID:', apiData.data.ClaimId);
        console.log('  Patient:', apiData.data.Patient?.FirstName, apiData.data.Patient?.LastName);
        console.log('  Full data:', apiData.data);
    } else {
        console.log('⚠️ No API data intercepted yet');
        console.log('   - Open a claim to trigger API call');
        console.log('   - Or check Network tab for /api/claims/ endpoints');
    }
    
    const bodyText = document.body.innerText;
    const allElements = document.querySelectorAll('*');
    
    // Search for claim number patterns
    const claimPatterns = [
        /claim\s*#?\s*:?\s*([A-Z0-9\-]+)/i,
        /claim\s*number\s*:?\s*([A-Z0-9\-]+)/i,
        /claim\s*id\s*:?\s*([A-Z0-9\-]+)/i
    ];
    
    console.log('🔎 Looking for claim identifiers...');
    for (const pattern of claimPatterns) {
        const match = bodyText.match(pattern);
        if (match) {
            console.log(`  ✓ Found potential claim #: "${match[1]}"`);
        }
    }
    
    // Search for common labels
    const labels = ['claim', 'patient', 'carrier', 'insurance', 'service date', 'procedure', 'charge', 'payment'];
    console.log('\n🏷️ Common labels found on page:');
    
    labels.forEach(labelText => {
        const elements = Array.from(allElements).filter(el => 
            el.textContent.toLowerCase().includes(labelText) && 
            el.textContent.length < 100
        );
        if (elements.length > 0) {
            console.log(`  "${labelText}": ${elements.length} elements`);
            elements.slice(0, 3).forEach(el => {
                console.log(`    - Tag: ${el.tagName}, Class: "${el.className}", Text: "${el.textContent.trim().substring(0, 50)}"`);
            });
        }
    });
    
    // Look for input fields and their labels
    console.log('\n📝 Input fields and nearby labels:');
    const inputs = document.querySelectorAll('input, select, textarea');
    inputs.forEach((input, i) => {
        if (i < 10 && input.value) { // Show first 10 with values
            const label = findLabelForInput(input);
            console.log(`  ${label || 'Unknown'}: "${input.value}"`);
        }
    });
    
    console.log('\n💡 Use this info to update extractClaimData() selectors\n');
}

function findLabelForInput(input) {
    // Try to find associated label
    if (input.id) {
        const label = document.querySelector(`label[for="${input.id}"]`);
        if (label) return label.textContent.trim();
    }
    
    // Look for nearby text
    const parent = input.parentElement;
    const prevSibling = input.previousElementSibling;
    
    if (prevSibling && prevSibling.tagName === 'LABEL') {
        return prevSibling.textContent.trim();
    }
    
    if (parent) {
        const parentText = parent.textContent.trim();
        if (parentText.length < 50) {
            return parentText.replace(input.value, '').trim();
        }
    }
    
    return null;
}

function extractFromApiData(apiData) {
    console.log('📦 Parsing Eyefinity claim API data...');
    const data = {};
    
    // Check if this is the Eyefinity claim API format
    if (apiData.ClaimId) {
        // Extract claim info
        data.claimNumber = String(apiData.ClaimId || '');
        data.claimStatus = apiData.Services && apiData.Services[0] ? apiData.Services[0].CurrentStatus : '';
        
        // Parse service date and derive ML features
        if (apiData.ServiceDate) {
            const dateObj = new Date(apiData.ServiceDate);
            data.serviceDate = dateObj.toLocaleDateString('en-US');
            data.serviceDayOfWeek = dateObj.getDay() + 1; // 1-7 (Monday-Sunday)
            data.serviceMonth = dateObj.getMonth() + 1; // 1-12
        } else {
            data.serviceDate = '';
            data.serviceDayOfWeek = 1;
            data.serviceMonth = 1;
        }
        
        // Extract patient info
        if (apiData.Patient) {
            data.patientName = `${apiData.Patient.FirstName || ''} ${apiData.Patient.LastName || ''}`.trim();
            
            if (apiData.Patient.BirthDate) {
                const dobObj = new Date(apiData.Patient.BirthDate);
                data.patientDOB = dobObj.toLocaleDateString('en-US');
                
                // Calculate age
                const today = new Date();
                data.patientAge = today.getFullYear() - dobObj.getFullYear();
            } else {
                data.patientDOB = '';
                data.patientAge = 0;
            }
            
            data.patientSex = apiData.Patient.Sex || '';
        }
        
        // Extract carrier/insurance info
        data.carrierName = apiData.Carrier ? apiData.Carrier.CarrierName : '';
        data.planName = apiData.PlanName || '';
        
        // Extract financial data
        data.chargeAmount = parseFloat(apiData.TotalCharge || 0);
        data.paidAmount = parseFloat(apiData.TotalAmountPaid || 0);
        data.outstandingAmount = parseFloat(apiData.BalanceDue || 0);
        
        // Calculate AR breakdown from services
        data.patientReceivable = 0;
        data.insuranceReceivable = 0;
        
        if (apiData.Services && Array.isArray(apiData.Services)) {
            apiData.Services.forEach(svc => {
                const receivable = parseFloat(svc.Receivables || 0);
                const patientPaid = parseFloat(svc.PatientPaid || 0);
                
                // Simplified: split receivables (in reality would need more logic)
                data.patientReceivable += patientPaid;
                data.insuranceReceivable += receivable - patientPaid;
            });
        }
        
        // Extract line items from Services
        data.lineItems = [];
        if (apiData.Services && Array.isArray(apiData.Services)) {
            data.lineItems = apiData.Services.map(svc => {
                const modifiers = [svc.ModifierCode1, svc.ModifierCode2, svc.ModifierCode3, svc.ModifierCode4]
                    .filter(m => m)
                    .join(',');
                
                return {
                    procedureCode: svc.ProcedureCode || '',
                    description: svc.ItemName || svc.ProcedureCodeDescription || '',
                    modifiers: modifiers,
                    chargeAmount: parseFloat(svc.Charge || 0)
                };
            });
        }
        
        console.log('✅ Successfully extracted from Eyefinity API:');
        console.log(`   Claim: ${data.claimNumber}`);
        console.log(`   Patient: ${data.patientName}`);
        console.log(`   Carrier: ${data.carrierName}`);
        console.log(`   Total Charge: $${data.chargeAmount}`);
        console.log(`   Line Items: ${data.lineItems.length}`);
        
        return data;
    }
    
    console.log('⚠️ API data is not in expected Eyefinity format');
    return data;
}

async function fetchClaimFromApi(claimId) {
    try {
        const url = `https://pm-ci.eyefinity.com/EPM/Legacy/LegacyBilling/api/claims/${claimId}`;
        console.log(`🌐 Fetching claim data from API: ${url}`);
        
        const response = await fetch(url, {
            method: 'GET',
            credentials: 'include', // Include cookies for authentication
            headers: {
                'Accept': 'application/json'
            }
        });
        
        if (!response.ok) {
            throw new Error(`API returned ${response.status}`);
        }
        
        const data = await response.json();
        console.log('✅ Successfully fetched claim data from API');
        return data;
    } catch (error) {
        console.error('❌ Failed to fetch from API:', error);
        return null;
    }
}

async function extractClaimData() {
    console.log('🚀 Starting claim data extraction...');
    console.log('📍 Current URL:', window.location.href);
    
    let claimId = null;
    
    // PRIORITY 1: Check manual input field
    const inputField = document.getElementById('aiClaimIdInput');
    if (inputField && inputField.value.trim()) {
        claimId = inputField.value.trim();
        console.log(`✓ Using MANUAL claim ID from input: ${claimId}`);
    }
    
    // STRATEGY 2: Check URL parameters (probably won't work but try anyway)
    if (!claimId) {
        const urlParams = new URLSearchParams(window.location.search);
        claimId = urlParams.get('ClaimID') || urlParams.get('claimId') || urlParams.get('claimid');
        if (claimId) {
            console.log(`✓ Found claim ID in URL: ${claimId}`);
        }
    }
    
    // STRATEGY 2: Search for data attributes in DOM
    if (!claimId) {
        console.log('🔍 Searching DOM for data attributes...');
        const elementsWithClaimId = document.querySelectorAll('[data-claim-id], [data-claimid], [data-claim]');
        for (const el of elementsWithClaimId) {
            claimId = el.getAttribute('data-claim-id') || el.getAttribute('data-claimid') || el.getAttribute('data-claim');
            if (claimId) {
                console.log(`✓ Found claim ID in data attribute: ${claimId}`);
                break;
            }
        }
    }
    
    // STRATEGY 3: Search all elements for ClaimID or similar attributes
    if (!claimId) {
        console.log('🔍 Searching all element attributes...');
        const allElements = document.querySelectorAll('*');
        for (const el of allElements) {
            for (const attr of el.attributes || []) {
                if (attr.name.toLowerCase().includes('claim') && /\d{6,}/.test(attr.value)) {
                    claimId = attr.value.match(/\d{6,}/)[0];
                    console.log(`✓ Found claim ID in ${attr.name}: ${claimId}`);
                    break;
                }
            }
            if (claimId) break;
        }
    }
    
    // STRATEGY 4: Search visible text in specific elements
    if (!claimId) {
        console.log('🔍 Searching visible text in headers and labels...');
        console.log('   Total elements to search:', document.querySelectorAll('h1, h2, h3, h4, h5, h6, .header, .title, label, span, div').length);
        
        const headers = document.querySelectorAll('h1, h2, h3, h4, h5, h6, .header, .title, label, span, div');
        let candidatesFound = 0;
        
        for (const header of headers) {
            const text = header.textContent?.trim();
            if (!text || text.length > 200) continue; // Skip empty or very long text
            
            if (text.includes('Claim') || text.includes('claim') || /\d{6,}/.test(text)) {
                candidatesFound++;
                if (candidatesFound <= 10) { // Log first 10 candidates
                    console.log(`   Candidate ${candidatesFound}: "${text.substring(0, 80)}"`);
                }
                
                const match = text.match(/Claim\s*(?:Detail|Number|#)?[:\s]*(\d{6,})/i);
                if (match && match[1] && match[1] !== '936' && !text.includes('Management')) {
                    claimId = match[1];
                    console.log(`✓ FOUND claim ID: ${claimId} in: "${text.substring(0, 80)}"`);
                    break;
                }
            }
        }
        console.log(`   Scanned ${candidatesFound} candidate elements`);
    }
    
    // STRATEGY 5: Search entire page text as last resort
    if (!claimId) {
        console.log('🔍 Searching entire page text...');
        const bodyText = document.body.innerText;
        const lines = bodyText.split('\n').map(l => l.trim()).filter(l => l.length > 0);
        console.log(`   Total non-empty lines: ${lines.length}`);
        
        let claimLines = lines.filter(l => l.toLowerCase().includes('claim'));
        console.log(`   Lines containing "claim": ${claimLines.length}`);
        console.log('   First 5 claim-related lines:');
        claimLines.slice(0, 5).forEach((line, i) => {
            console.log(`     ${i + 1}. "${line.substring(0, 80)}"`);
        });
        
        for (const line of lines) {
            if ((line.includes('Claim') || line.includes('claim')) && /\d{6,}/.test(line) && !line.includes('Management')) {
                const match = line.match(/(\d{6,})/);
                if (match) {
                    claimId = match[1];
                    console.log(`✓ FOUND potential claim ID: ${claimId} in line: "${line.substring(0, 80)}"`);
                    break;
                }
            }
        }
    }
    
    // FINAL CHECK: Print summary
    if (!claimId) {
        console.log('❌ ============================================');
        console.log('❌ CLAIM ID NOT FOUND ANYWHERE!');
        console.log('❌ ============================================');
        console.log('📄 Page title:', document.title);
        console.log('📄 Page URL:', window.location.href);
        console.log('📄 First 500 chars of visible text:');
        console.log(document.body.innerText.substring(0, 500));
        console.log('❌ ============================================');
    }
    
    if (claimId) {
        console.log(`📋 Claim ID: ${claimId} - fetching from API...`);
        const apiData = await fetchClaimFromApi(claimId);
        if (apiData) {
            console.log('✅ API fetch successful, parsing data...');
            return extractFromApiData(apiData);
        } else {
            console.log('⚠️ API fetch failed, will try other methods');
        }
    } else {
        console.log('⚠️ No claim ID found in page text');
    }
    
    // PRIORITY 2: Check if we have intercepted API data
    if (interceptedClaimData && interceptedClaimData.data) {
        console.log('✨ Using intercepted API data from event:', interceptedClaimData.url);
        return extractFromApiData(interceptedClaimData.data);
    }
    
    if (window.__claimApiData__ && window.__claimApiData__.data) {
        console.log('✨ Using intercepted API data from window:', window.__claimApiData__.url);
        return extractFromApiData(window.__claimApiData__.data);
    }
    
    console.log('⚠️ No API data available, falling back to DOM extraction');
    const data = {};
    
    // Helper to get text from label-value pairs
    function getValueByLabel(labelText) {
        // Try multiple strategies
        
        // Strategy 1: Look for the exact text pattern in body
        const pageText = document.body.innerText;
        
        // Try "Label: Value" format
        const pattern1 = new RegExp(labelText + '\\s*:\\s*([^\\n]+)', 'i');
        const match1 = pageText.match(pattern1);
        if (match1 && match1[1].trim()) {
            console.log(`  Found "${labelText}": ${match1[1].trim()}`);
            return match1[1].trim();
        }
        
        // Strategy 2: Look in all elements
        const allElements = document.querySelectorAll('*');
        for (const el of allElements) {
            const text = el.textContent;
            if (el.children.length === 0 && text.toLowerCase().includes(labelText.toLowerCase())) {
                // This element contains the label, check siblings
                const nextSibling = el.nextElementSibling;
                if (nextSibling && nextSibling.children.length === 0) {
                    const value = nextSibling.textContent.trim();
                    if (value && value.length < 100) {
                        console.log(`  Found "${labelText}" via sibling: ${value}`);
                        return value;
                    }
                }
                
                // Check parent's next child
                const parent = el.parentElement;
                if (parent) {
                    const children = Array.from(parent.children);
                    const idx = children.indexOf(el);
                    if (idx >= 0 && idx + 1 < children.length) {
                        const value = children[idx + 1].textContent.trim();
                        if (value && value.length < 100) {
                            console.log(`  Found "${labelText}" via parent child: ${value}`);
                            return value;
                        }
                    }
                }
            }
        }
        
        console.log(`  ⚠️ Could not find "${labelText}"`);
        return '';
    }
    
    // Extract from the claim detail modal
    const domText = document.body.innerText;
    console.log('🔍 Starting extraction from modal...');
    console.log('📄 Full page text sample (first 2000 chars):');
    console.log(domText.substring(0, 2000));
    console.log('...(truncated)');
    
    // Claim number - look for pattern
    const domClaimMatch = domText.match(/Claim\s+Detail:\s*Claim\s+#(\d+)|Claim\s+#:?\s*(\d+)/i);
    data.claimNumber = domClaimMatch ? (domClaimMatch[1] || domClaimMatch[2]) : '';
    console.log(`  Claim #: ${data.claimNumber}`);
    
    // Claim status
    data.claimStatus = getValueByLabel('Claim Status');
    console.log(`  Status: ${data.claimStatus}`);
    
    // Service date
    data.serviceDate = getValueByLabel('Service Date');
    console.log(`  Service Date: ${data.serviceDate}`);
    
    // Extract patient info
    data.patientName = getValueByLabel('Patient Name');
    console.log(`  Patient: ${data.patientName}`);
    
    data.patientDOB = getValueByLabel('Patient DOB');
    console.log(`  DOB: ${data.patientDOB}`);
    // Calculate age from DOB
    if (data.patientDOB) {
        const dobMatch = data.patientDOB.match(/(\d+)\/(\d+)\/(\d+)/);
        if (dobMatch) {
            const dob = new Date(dobMatch[3], dobMatch[1] - 1, dobMatch[2]);
            const today = new Date();
            data.patientAge = today.getFullYear() - dob.getFullYear();
        }
        // Also try to extract from "Age (58)" format
        const ageMatch = document.body.innerText.match(/Age\s*\((\d+)\)/);
        if (ageMatch) {
            data.patientAge = parseInt(ageMatch[1]);
        }
    }
    
    data.patientSex = ''; // Not visible in the modal
    
    // Extract insurance info
    data.carrierName = getValueByLabel('Carrier');
    console.log(`  Carrier: ${data.carrierName}`);
    
    data.planName = getValueByLabel('Plan');
    console.log(`  Plan: ${data.planName}`);
    
    // Extract financial data - try both label search and regex
    let chargeStr = getValueByLabel('Charge Amount');
    if (!chargeStr) {
        const chargeMatch = domText.match(/Charge\s+Amount:\s*\$?([\d,]+\.?\d*)/i);
        if (chargeMatch) chargeStr = chargeMatch[1];
    }
    data.chargeAmount = parseFloat((chargeStr || '0').replace(/[^0-9.]/g, '')) || 0;
    console.log(`  Charge: $${data.chargeAmount}`);
    
    let paidStr = getValueByLabel('Paid Amount');
    if (!paidStr) {
        const paidMatch = domText.match(/Paid\s+Amount:\s*\$?([\d,]+\.?\d*)/i);
        if (paidMatch) paidStr = paidMatch[1];
    }
    data.paidAmount = parseFloat((paidStr || '0').replace(/[^0-9.]/g, '')) || 0;
    console.log(`  Paid: $${data.paidAmount}`);
    
    let insARStr = getValueByLabel('Insurance Receivable');
    if (!insARStr) {
        const insARMatch = domText.match(/Insurance\s+Receivable:\s*\$?([\d,]+\.?\d*)/i);
        if (insARMatch) insARStr = insARMatch[1];
    }
    data.insuranceReceivable = parseFloat((insARStr || '0').replace(/[^0-9.]/g, '')) || 0;
    console.log(`  Insurance AR: $${data.insuranceReceivable}`);
    
    let patARStr = getValueByLabel('Patient Receivable');
    if (!patARStr) {
        const patARMatch = domText.match(/Patient\s+Receivable:\s*\$?([\d,]+\.?\d*)/i);
        if (patARMatch) patARStr = patARMatch[1];
    }
    data.patientReceivable = parseFloat((patARStr || '0').replace(/[^0-9.]/g, '')) || 0;
    console.log(`  Patient AR: $${data.patientReceivable}`);
    
    // Extract line items
    data.lineItems = extractLineItems();
    
    return data;
}

function extractLineItems() {
    const lineItems = [];
    
    console.log('🔍 Looking for line items table...');
    
    // Find the line items table
    const tables = document.querySelectorAll('table');
    console.log(`  Found ${tables.length} total tables on page`);
    
    let lineItemTable = null;
    
    for (let i = 0; i < tables.length; i++) {
        const table = tables[i];
        const text = table.innerText.toLowerCase();
        console.log(`  Table ${i + 1}: ${text.substring(0, 100)}...`);
        
        if (text.includes('proc. code') || text.includes('procedure code') || text.includes('item type') || text.includes('charge')) {
            lineItemTable = table;
            console.log(`  ✓ Selected table ${i + 1} as line items table`);
            break;
        }
    }
    
    if (!lineItemTable) {
        console.log('⚠️ Line items table not found');
        return lineItems;
    }
    
    const rows = lineItemTable.querySelectorAll('tbody tr, tr');
    console.log(`📋 Processing ${rows.length} rows...`);
    
    for (let rowIdx = 0; rowIdx < rows.length; rowIdx++) {
        const row = rows[rowIdx];
        const cells = row.querySelectorAll('td, th');
        
        if (cells.length < 3) {
            console.log(`  Row ${rowIdx + 1}: Skipped (only ${cells.length} cells)`);
            continue;
        }
        
        // Extract text from cells
        const cellTexts = Array.from(cells).map(cell => cell.innerText.trim());
        console.log(`  Row ${rowIdx + 1}: ${cellTexts.join(' | ')}`);
        
        // Look for procedure code (V-codes, D-codes, E-codes, or 5-digit CPT codes)
        let procCode = '';
        let description = '';
        let modifiers = '';
        let charge = 0;
        
        for (let i = 0; i < cellTexts.length; i++) {
            const text = cellTexts[i];
            
            // Procedure code patterns - more flexible
            if (/^[VDES]\d{4}/.test(text) || /^\d{5}$/.test(text)) {
                procCode = text;
                console.log(`    Found proc code: ${procCode}`);
            }
            
            // Description (usually near the beginning)
            if (i < 3 && text.length > 3 && text.length < 100) {
                if (!description || text.length > description.length) {
                    description = text;
                }
            }
            
            // Modifiers (like "21,22" or "21, 22")
            if (/^\d{2}(,\s*\d{2})*$/.test(text)) {
                modifiers = text;
                console.log(`    Found modifiers: ${modifiers}`);
            }
            
            // Charge amount - look for money format
            if (/\$[\d,]+\.\d{2}/.test(text)) {
                const match = text.match(/\$([\d,]+\.\d{2})/);
                if (match) {
                    const amount = parseFloat(match[1].replace(/,/g, ''));
                    if (amount > charge) {
                        charge = amount;
                    }
                }
            }
        }
        
        if (procCode) {
            const item = {
                procedureCode: procCode,
                description: description || '',
                modifiers: modifiers || '',
                chargeAmount: charge
            };
            lineItems.push(item);
            console.log(`  ✅ Extracted line item: ${procCode} - ${description} - $${charge}`);
        } else {
            console.log(`  Row ${rowIdx + 1}: No proc code found`);
        }
    }
    
    console.log(`📋 Total extracted: ${lineItems.length} line items`);
    return lineItems;
}

function getTextContent(selectors) {
    const selectorList = selectors.split(',');
    for (const selector of selectorList) {
        const element = document.querySelector(selector.trim());
        if (element) {
            return element.textContent.trim() || element.value;
        }
    }
    return '';
}

function parseAmount(text) {
    if (!text) return 0;
    return parseFloat(text.replace(/[$,]/g, '')) || 0;
}

function calculateAge(dobString) {
    if (!dobString) return 0;
    try {
        const dob = new Date(dobString);
        const today = new Date();
        let age = today.getFullYear() - dob.getFullYear();
        const m = today.getMonth() - dob.getMonth();
        if (m < 0 || (m === 0 && today.getDate() < dob.getDate())) {
            age--;
        }
        return age;
    } catch {
        return 0;
    }
}

function extractLineItems() {
    const lineItems = [];
    const table = document.querySelector('#lineItemsTable, [class*="line-items"]');
    
    if (!table) return lineItems;
    
    const rows = table.querySelectorAll('tbody tr');
    rows.forEach(row => {
        const cells = row.querySelectorAll('td');
        if (cells.length >= 8) {
            lineItems.push({
                procedureCode: cells[2]?.textContent.trim(),
                modifiers: cells[3]?.textContent.trim(),
                quantity: parseInt(cells[5]?.textContent) || 1,
                charge: parseAmount(cells[9]?.textContent),
                paid: parseAmount(cells[10]?.textContent),
                outstanding: parseAmount(cells[11]?.textContent)
            });
        }
    });
    
    return lineItems;
}

async function getRecommendations(claimData) {
    try {
        // ML service expects one record per line item
        const payload = [];
        
        if (claimData.lineItems && claimData.lineItems.length > 0) {
            claimData.lineItems.forEach((lineItem, index) => {
                payload.push({
                    ClaimId: parseInt(claimData.claimNumber) || 0,
                    LineItemId: index + 1,
                    CarrierName: claimData.carrierName || claimData.carrier || '',
                    PlanName: claimData.planName || claimData.plan || '',
                    ProcedureCode: lineItem.procedureCode || '',
                    PatientAge: parseInt(claimData.patientAge) || 0,
                    PatientSex: claimData.patientSex || 'U',
                    ServiceDayOfWeek: claimData.serviceDayOfWeek || 1,
                    ServiceMonth: claimData.serviceMonth || 1,
                    ChargeAmount: parseFloat(lineItem.chargeAmount) || 0,
                    // Required statistical features (use defaults since no historical data)
                    HasAdjustment: false,
                    AvgFinalInsPayment: 100.0,  // Typical average
                    AvgFinalPatPayment: 20.0,   // Typical average
                    AvgPaymentRate: 0.75,       // 75% payment rate
                    StdDevInsPayment: 25.0,     // Typical std dev
                    OutstandingRate: 0.10       // 10% outstanding rate
                });
            });
        } else {
            // Fallback: single record without line item
            payload.push({
                ClaimId: parseInt(claimData.claimNumber) || 0,
                LineItemId: 1,
                CarrierName: claimData.carrierName || claimData.carrier || '',
                PlanName: claimData.planName || claimData.plan || '',
                ProcedureCode: '',
                PatientAge: parseInt(claimData.patientAge) || 0,
                PatientSex: claimData.patientSex || 'U',
                ServiceDayOfWeek: claimData.serviceDayOfWeek || 1,
                ServiceMonth: claimData.serviceMonth || 1,
                ChargeAmount: parseFloat(claimData.chargeAmount) || 0,
                // Required statistical features
                HasAdjustment: false,
                AvgFinalInsPayment: 100.0,
                AvgFinalPatPayment: 20.0,
                AvgPaymentRate: 0.75,
                StdDevInsPayment: 25.0,
                OutstandingRate: 0.10
            });
        }
        
        console.log('📤 Sending to ML service:', payload);
        
        const response = await fetch(`${ML_SERVICE_URL}/api/predict`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify(payload)
        });
        
        console.log('📥 ML service response status:', response.status);
        
        if (!response.ok) {
            const errorText = await response.text();
            console.error('❌ ML service error response:', errorText);
            throw new Error(`ML service error: ${response.status} - ${errorText}`);
        }
        
        const predictions = await response.json();
        console.log('✅ ML predictions received:', predictions);
        
        // Generate recommendations based on predictions
        return generateRecommendations(claimData, predictions[0]);
        
    } catch (error) {
        console.warn('ML service error, using fallback analysis:', error);
        return generateFallbackRecommendations(claimData);
    }
}

function generateRecommendations(claimData, prediction) {
    const recommendations = [];
    
    const actualPayment = claimData.paidAmount;
    const predictedPayment = prediction.PredictedInsPayment + prediction.PredictedPatPayment;
    const gap = predictedPayment - actualPayment;
    
    if (Math.abs(gap) >= 10) {
        if (claimData.claimStatus.toLowerCase().includes('ready to bill')) {
            recommendations.push({
                issueType: 'CLAIM_NOT_SUBMITTED',
                priority: 'critical',
                field: 'Claim Status',
                currentValue: claimData.claimStatus,
                suggestedValue: 'Submit to Carrier',
                reason: 'Claim ready but not submitted',
                expectedIncrease: predictedPayment,
                confidence: 0.95
            });
        } else if (!claimData.lineItems[0]?.modifiers && gap > 50) {
            recommendations.push({
                issueType: 'MISSING_MODIFIER',
                priority: 'high',
                field: 'Modifiers',
                currentValue: '',
                suggestedValue: 'Review carrier guidelines',
                reason: 'Procedure may require modifier',
                expectedIncrease: gap,
                confidence: 0.80
            });
        } else if (actualPayment > 0 && gap > 50) {
            recommendations.push({
                issueType: 'UNDERPAYMENT',
                priority: 'high',
                field: 'Follow-up',
                currentValue: `Paid: $${actualPayment}`,
                suggestedValue: `Expected: $${predictedPayment.toFixed(2)}`,
                reason: 'Payment significantly below expected',
                expectedIncrease: gap,
                confidence: 0.75
            });
        }
    }
    
    if (claimData.patientReceivable > 10) {
        recommendations.push({
            issueType: 'PATIENT_BALANCE_DUE',
            priority: 'medium',
            field: 'Patient Statement',
            currentValue: `$${claimData.patientReceivable}`,
            suggestedValue: 'Send patient statement',
            reason: 'Patient has outstanding balance',
            expectedIncrease: claimData.patientReceivable,
            confidence: 0.90
        });
    }
    
    return recommendations;
}

function generateFallbackRecommendations(claimData) {
    // Simple rule-based recommendations when ML is unavailable
    const recommendations = [];
    
    if (claimData.paidAmount === 0 && claimData.chargeAmount > 0) {
        recommendations.push({
            issueType: 'NO_PAYMENT',
            priority: 'high',
            field: 'Follow-up',
            currentValue: 'No payment received',
            suggestedValue: 'Review claim status with carrier',
            reason: 'Claim submitted but no payment received',
            expectedIncrease: claimData.chargeAmount * 0.7,
            confidence: 0.60
        });
    }
    
    return recommendations;
}

function showDebugPanel(claimData) {
    // Remove existing debug panel
    const existingDebug = document.getElementById('aiDebugPanel');
    if (existingDebug) existingDebug.remove();
    
    const container = document.createElement('div');
    container.id = 'ai-analyze-container';
    container.style.cssText = `
        display: flex;
        align-items: center;
        gap: 8px;
        margin-left: 8px;
    `;
    
    // Input field for manual claim ID entry
    const input = document.createElement('input');
    input.id = 'ai-claim-id-input';
    input.type = 'text';
    input.placeholder = 'Claim ID (optional)';
    input.style.cssText = `
        padding: 8px 12px;
        border: 2px solid #e0e0e0;
        border-radius: 6px;
        font-size: 14px;
        width: 140px;
        transition: border-color 0.3s ease;
    `;
    
    input.addEventListener('focus', () => {
        input.style.borderColor = '#667eea';
    });
    
    input.addEventListener('blur', () => {
        input.style.borderColor = '#e0e0e0';
    });
    
    // Analyze button
    const button = document.createElement('button');
    button.id = 'ai-analyze-button';
    button.innerHTML = ' Analyze';
    button.style.cssText = `
        background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
        color: white;
        border: none;
        padding: 8px 16px;
        border-radius: 6px;
        cursor: pointer;
        font-weight: 600;
        font-size: 14px;
        box-shadow: 0 2px 4px rgba(0,0,0,0.1);
        transition: all 0.3s ease;
    `;
    
    button.addEventListener('mouseenter', () => {
        button.style.transform = 'translateY(-1px)';
        button.style.boxShadow = '0 4px 8px rgba(0,0,0,0.2)';
    });
    
    button.addEventListener('mouseleave', () => {
        button.style.transform = 'translateY(0)';
        button.style.boxShadow = '0 2px 4px rgba(0,0,0,0.1)';
    });
    
    button.addEventListener('click', analyzeClaim);
    
    container.appendChild(input);
    container.appendChild(button);
    
    // Create debug panel
    const panel = document.createElement('div');
    panel.id = 'aiDebugPanel';
    panel.style.cssText = `
        position: fixed;
        bottom: 20px;
        left: 20px;
        width: 400px;
        max-height: 500px;
        background: #1a1a1a;
        color: #00ff00;
        border: 2px solid #00ff00;
        border-radius: 8px;
        padding: 15px;
        font-family: 'Courier New', monospace;
        font-size: 12px;
        z-index: 10000;
        overflow-y: auto;
        box-shadow: 0 4px 20px rgba(0,255,0,0.3);
    `;
    
    panel.innerHTML = `
        <div style="display: flex; justify-content: space-between; align-items: center; margin-bottom: 10px;">
            <strong style="color: #00ff00;"> DEBUG: Extracted Data</strong>
            <button onclick="this.parentElement.parentElement.remove()" style="background: none; border: none; color: #00ff00; font-size: 20px; cursor: pointer;">×</button>
        </div>
        <div style="background: #000; padding: 10px; border-radius: 4px; margin-bottom: 10px;">
            <div style="color: #ffff00; margin-bottom: 5px;"> CLAIM INFO:</div>
            <div>• Number: ${claimData.claimNumber || '<span style="color:red">MISSING</span>'}</div>
            <div>• Status: ${claimData.claimStatus || '<span style="color:red">MISSING</span>'}</div>
            <div>• Carrier: ${claimData.carrier || '<span style="color:red">MISSING</span>'}</div>
            <div>• Service Date: ${claimData.serviceDate || '<span style="color:red">MISSING</span>'}</div>
        </div>
        <div style="background: #000; padding: 10px; border-radius: 4px; margin-bottom: 10px;">
            <div style="color: #ffff00; margin-bottom: 5px;">👤 PATIENT:</div>
            <div>• Name: ${claimData.patientName || '<span style="color:red">MISSING</span>'}</div>
            <div>• DOB: ${claimData.patientDOB || '<span style="color:red">MISSING</span>'}</div>
            <div>• Age: ${claimData.patientAge || '<span style="color:red">MISSING</span>'}</div>
        </div>
        <div style="background: #000; padding: 10px; border-radius: 4px; margin-bottom: 10px;">
            <div style="color: #ffff00; margin-bottom: 5px;">💰 FINANCIAL:</div>
            <div>• Charged: $${claimData.chargedAmount || 0}</div>
            <div>• Paid: $${claimData.paidAmount || 0}</div>
            <div>• Outstanding: $${claimData.outstandingAmount || 0}</div>
            <div>• Patient Receivable: $${claimData.patientReceivable || 0}</div>
        </div>
        <div style="background: #000; padding: 10px; border-radius: 4px;">
            <div style="color: #ffff00; margin-bottom: 5px;">🔧 LINE ITEMS:</div>
            <div>• Count: ${claimData.lineItems?.length || 0}</div>
            ${claimData.lineItems?.length > 0 ? claimData.lineItems.map((item, i) => `
                <div style="margin-left: 10px; margin-top: 5px; padding: 5px; background: #111; border-left: 2px solid #00ff00;">
                    <div>Item ${i + 1}: ${item.procedureCode || 'N/A'}</div>
                    <div>Modifiers: ${item.modifiers || 'None'}</div>
                    <div>Charge: $${item.chargeAmount || 0}</div>
                </div>
            `).join('') : '<div style="color:red;">No line items found</div>'}
        </div>
        <div style="margin-top: 10px; padding: 10px; background: #002200; border-radius: 4px; font-size: 10px;">
            <div>💡 Check console for full details</div>
            <div>💡 This panel shows what's sent to ML</div>
        </div>
    `;
    
    document.body.appendChild(panel);
}

function displayRecommendations(recommendations, claimData) {
    // Remove existing panel if any
    const existingPanel = document.getElementById('aiRecommendationsPanel');
    if (existingPanel) existingPanel.remove();
    
    // Create recommendations panel
    const panel = document.createElement('div');
    panel.id = 'aiRecommendationsPanel';
    panel.className = 'ai-recommendations-panel';
    
    if (recommendations.length === 0) {
        panel.innerHTML = `
            <div class="ai-panel-header">
                <h3>✅ AI Analysis Complete</h3>
                <button class="ai-close-btn" onclick="this.parentElement.parentElement.remove()">×</button>
            </div>
            <div class="ai-panel-body">
                <p>No significant issues detected. Claim appears to be processing normally.</p>
            </div>
        `;
    } else {
        panel.innerHTML = `
            <div class="ai-panel-header">
                <h3>🤖 AI Recommendations (${recommendations.length})</h3>
                <button class="ai-close-btn" onclick="this.parentElement.parentElement.remove()">×</button>
            </div>
            <div class="ai-panel-body">
                ${recommendations.map((rec, i) => `
                    <div class="ai-recommendation ${rec.priority}">
                        <div class="ai-rec-header">
                            <span class="ai-rec-priority">${getPriorityIcon(rec.priority)} ${rec.priority.toUpperCase()}</span>
                            <span class="ai-rec-type">${rec.issueType.replace(/_/g, ' ')}</span>
                        </div>
                        <div class="ai-rec-content">
                            <strong>${rec.field}:</strong> ${rec.currentValue || '(empty)'} → ${rec.suggestedValue}
                        </div>
                        <div class="ai-rec-reason">${rec.reason}</div>
                        <div class="ai-rec-impact">
                            Expected: <strong class="ai-amount">$${rec.expectedIncrease.toFixed(2)}</strong>
                            | Confidence: <strong>${(rec.confidence * 100).toFixed(0)}%</strong>
                        </div>
                    </div>
                `).join('')}
            </div>
            <div class="ai-panel-footer">
                <button class="ai-btn-secondary" onclick="window.open('http://localhost:5002/dashboard', '_blank')">
                    📊 View Dashboard
                </button>
                <button class="ai-btn-primary" onclick="alert('Auto-apply coming soon!')">
                    ✓ Apply All
                </button>
            </div>
        `;
    }
    
    // Insert panel into page
    const claimDetail = document.querySelector('.claim-detail, #claimDetail, [class*="claim-detail"]') || document.body;
    claimDetail.insertBefore(panel, claimDetail.firstChild);
    
    // Scroll panel into view
    panel.scrollIntoView({ behavior: 'smooth', block: 'start' });
}

function getPriorityIcon(priority) {
    switch (priority) {
        case 'critical': return '🔴';
        case 'high': return '🟡';
        case 'medium': return '🔵';
        default: return '⚪';
    }
}

function showError(message) {
    const panel = document.createElement('div');
    panel.className = 'ai-error-panel';
    panel.innerHTML = `
        <div class="ai-error-content">
            <span class="ai-error-icon">⚠️</span>
            <span class="ai-error-text">${message}</span>
            <button class="ai-close-btn" onclick="this.parentElement.parentElement.remove()">×</button>
        </div>
    `;
    
    document.body.appendChild(panel);
    
    setTimeout(() => panel.remove(), 5000);
}

async function saveToDashboard(data) {
    try {
        await fetch(`${DASHBOARD_URL}/api/recommendations`, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify(data)
        });
    } catch (error) {
        console.warn('Could not save to dashboard:', error);
    }
}

function observePageChanges() {
    // Watch for URL changes in SPA
    let lastUrl = location.href;
    new MutationObserver(() => {
        const url = location.href;
        if (url !== lastUrl) {
            lastUrl = url;
            setTimeout(() => {
                if (isClaimDetailPage()) {
                    injectAnalyzeButton();
                }
            }, 1000);
        }
    }).observe(document.body, {
        subtree: true,
        childList: true
    });
}
