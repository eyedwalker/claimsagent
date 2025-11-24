// Claims Assistant - Content Script
// Extracts order data from Eyefinity and shows ML pricing

// Default API URL (can be overridden in extension settings)
let API_BASE_URL = 'http://localhost:5033/api';

// Load API URL from storage on startup
chrome.storage.sync.get(['apiBaseUrl'], function(result) {
    if (result.apiBaseUrl) {
        API_BASE_URL = result.apiBaseUrl;
        console.log('📡 Claims Assistant: Using API URL from settings:', API_BASE_URL);
    } else {
        console.log('📡 Claims Assistant: Using default API URL:', API_BASE_URL);
    }
});

class OrderDataExtractor {
    /**
     * Extract order data from the Eyefinity page
     */
    extractOrderData() {
        try {
            // Extract patient ID from URL
            const urlParams = new URLSearchParams(window.location.search);
            const patientId = urlParams.get('Id');
            
            // Extract order details from the page
            const orderData = {
                PatientInternalId: parseInt(patientId) || 0,
                OrderType: this.determineOrderType(),
                OrderDate: new Date().toISOString(),
                EyeglassDetail: this.extractEyeglassDetails(),
                OfficeExternalId: this.extractOfficeId(),
                ProviderEmployeeInternalId: 0, // Will be set by backend
                PreliminaryEligibilityInternalId: this.extractEligibilityId()
            };
            
            console.log('📦 Extracted Order Data:', orderData);
            return orderData;
        } catch (error) {
            console.error('❌ Failed to extract order data:', error);
            return null;
        }
    }
    
    /**
     * Determine order type from page
     */
    determineOrderType() {
        const pageTitle = document.title.toLowerCase();
        
        if (pageTitle.includes('eyeglass')) return 'E';
        if (pageTitle.includes('contact')) return 'C';
        if (pageTitle.includes('exam')) return 'M';
        
        return 'E'; // Default to eyeglass
    }
    
    /**
     * Extract eyeglass order details
     */
    extractEyeglassDetails() {
        const details = {
            EyeglassOrderType: 1, // Default to complete pair
            HasProgressiveLens: false,
            HasPhotochromicLens: false,
            HasAntiReflectiveCoating: false,
            HasPolycarbonate: false,
            FrameRetail: 0,
            LensRetail: 0
        };
        
        // Check page content for lens types and features
        const pageText = document.body.innerText.toLowerCase();
        
        // Detect lens types
        if (pageText.includes('progressive') || pageText.includes('varilux')) {
            details.HasProgressiveLens = true;
        }
        
        // Detect coatings
        if (pageText.includes('anti-reflective') || pageText.includes('ar coat')) {
            details.HasAntiReflectiveCoating = true;
        }
        
        if (pageText.includes('polycarbonate')) {
            details.HasPolycarbonate = true;
        }
        
        if (pageText.includes('photochromic') || pageText.includes('transitions')) {
            details.HasPhotochromicLens = true;
        }
        
        // Try to extract frame information
        const frameName = document.querySelector('[data-field="frame-name"]')?.textContent || '';
        if (frameName) {
            console.log('🖼️ Frame:', frameName);
        }
        
        return details;
    }
    
    /**
     * Extract office ID
     */
    extractOfficeId() {
        // Try to find office ID in the page or session
        const officeElement = document.querySelector('[data-office-id]');
        if (officeElement) {
            return officeElement.dataset.officeId;
        }
        
        // Default fallback
        return "936";
    }
    
    /**
     * Extract eligibility ID
     */
    extractEligibilityId() {
        // Look for eligibility information in the insurance section
        const eligibilityElement = document.querySelector('[data-eligibility-id]');
        if (eligibilityElement) {
            return parseInt(eligibilityElement.dataset.eligibilityId);
        }
        
        // Try to find in the Auth# field
        const authElement = document.querySelector('[id*="Auth"]');
        if (authElement && authElement.textContent) {
            const authNumber = parseInt(authElement.textContent.replace(/\D/g, ''));
            if (!isNaN(authNumber)) {
                return authNumber;
            }
        }
        
        return 0;
    }
    
    /**
     * Extract insurance carrier and plan from the page
     */
    extractInsuranceInfo() {
        const insuranceInfo = {
            carrierName: null,
            planName: null
        };
        
        // Strategy 1: Look in the Pricing section for insurance text
        // Example: "EyeMed / Eyemed Manual Plan"
        const pricingSections = document.querySelectorAll('[class*="pricing"], [class*="insurance"]');
        for (const section of pricingSections) {
            const text = section.innerText || section.textContent;
            
            // Look for pattern: "CarrierName / Plan Name"
            const insuranceMatch = text.match(/([A-Za-z\s]+)\s*\/\s*([A-Za-z\s]+Plan)/i);
            if (insuranceMatch) {
                insuranceInfo.carrierName = insuranceMatch[1].trim();
                insuranceInfo.planName = insuranceMatch[2].trim();
                console.log('📋 Found insurance info (Strategy 1):', insuranceInfo);
                return insuranceInfo;
            }
        }
        
        // Strategy 2: Check all text content on page for insurance patterns
        const bodyText = document.body.innerText;
        
        // Common carrier patterns
        const carriers = ['VSP', 'EyeMed', 'Eyemed', 'Davis Vision', 'Spectera', 'United Healthcare', 
                         'UHC', 'Aetna', 'Cigna', 'Humana', 'Blue Cross', 'BCBS', 'Medicare', 'Medicaid'];
        
        for (const carrier of carriers) {
            const regex = new RegExp(`${carrier}\\s*\\/\\s*([A-Za-z\\s]+(?:Plan|Choice|Select|Signature))`, 'i');
            const match = bodyText.match(regex);
            if (match) {
                insuranceInfo.carrierName = carrier;
                insuranceInfo.planName = match[1].trim();
                console.log('📋 Found insurance info (Strategy 2):', insuranceInfo);
                return insuranceInfo;
            }
        }
        
        // Strategy 3: Look for standalone carrier name
        for (const carrier of carriers) {
            if (bodyText.includes(carrier)) {
                insuranceInfo.carrierName = carrier;
                console.log('📋 Found carrier only (Strategy 3):', carrier);
                return insuranceInfo;
            }
        }
        
        console.log('⚠️ Could not extract insurance info from page');
        return insuranceInfo;
    }
}

class PricingOverlay {
    constructor() {
        this.overlay = null;
        this.isVisible = false;
    }
    
    /**
     * Create and inject the pricing overlay
     */
    create() {
        if (this.overlay) return;
        
        this.overlay = document.createElement('div');
        this.overlay.id = 'ml-pricing-overlay';
        this.overlay.innerHTML = `
            <div class="ml-pricing-header">
                <h3>🤖 ML Pricing Assistant</h3>
                <button id="ml-pricing-close">×</button>
            </div>
            <div class="ml-pricing-body">
                <div class="ml-pricing-loading">
                    <div class="spinner"></div>
                    <p>Analyzing order with ML...</p>
                </div>
                <div class="ml-pricing-content" style="display: none;"></div>
                <div class="ml-pricing-error" style="display: none;"></div>
            </div>
            <div class="ml-pricing-footer">
                <button id="ml-pricing-refresh">🔄 Refresh Pricing</button>
                <span class="ml-pricing-timestamp"></span>
            </div>
        `;
        
        document.body.appendChild(this.overlay);
        
        // Event listeners
        document.getElementById('ml-pricing-close').addEventListener('click', () => this.hide());
        document.getElementById('ml-pricing-refresh').addEventListener('click', () => this.refresh());
        
        this.show();
    }
    
    /**
     * Show pricing results
     */
    showResults(pricing) {
        console.log('📊 Showing pricing results in overlay:', pricing);
        
        if (!this.overlay) {
            console.error('❌ Overlay not found!');
            return;
        }
        
        const contentDiv = this.overlay.querySelector('.ml-pricing-content');
        
        if (!contentDiv) {
            console.error('❌ Content div not found!');
            return;
        }
        
        // Build retail comparison if available
        let retailSection = '';
        if (pricing.retailComparison && pricing.retailComparison.totalRetail > 0) {
            const savings = pricing.retailComparison.totalRetail - pricing.estimatedTotalPayment;
            retailSection = `
                <div class="retail-comparison">
                    <h4>💰 Price Comparison</h4>
                    <div class="comparison-row">
                        <span>Retail Price:</span>
                        <span class="retail-price">$${pricing.retailComparison.totalRetail.toFixed(2)}</span>
                    </div>
                    <div class="comparison-row">
                        <span>ML Predicted Total:</span>
                        <span class="ml-price">$${pricing.estimatedTotalPayment.toFixed(2)}</span>
                    </div>
                    <div class="comparison-row savings">
                        <span>Estimated Savings:</span>
                        <span class="savings-amount">$${savings.toFixed(2)}</span>
                    </div>
                </div>
            `;
        }
        
        contentDiv.innerHTML = `
            ${retailSection}
            
            <div class="pricing-card">
                <h4>🤖 ML Insurance Prediction</h4>
                <div class="pricing-row">
                    <span class="label">Insurance Payment:</span>
                    <span class="value insurance">$${pricing.estimatedInsurancePayment.toFixed(2)}</span>
                </div>
                <div class="pricing-row">
                    <span class="label">Patient Payment:</span>
                    <span class="value patient">$${pricing.estimatedPatientPayment.toFixed(2)}</span>
                </div>
                <div class="pricing-row total">
                    <span class="label">Total Expected:</span>
                    <span class="value">$${pricing.estimatedTotalPayment.toFixed(2)}</span>
                </div>
            </div>
            
            <div class="pricing-details">
                <div class="detail-row">
                    <span class="label">Carrier:</span>
                    <span class="value">${pricing.carrierName || 'N/A'}</span>
                </div>
                <div class="detail-row">
                    <span class="label">Plan:</span>
                    <span class="value">${pricing.planName || 'N/A'}</span>
                </div>
                <div class="detail-row">
                    <span class="label">Confidence:</span>
                    <span class="value">${(pricing.confidence * 100).toFixed(0)}%</span>
                    <div class="confidence-bar">
                        <div class="confidence-fill" style="width: ${(pricing.confidence * 100).toFixed(0)}%"></div>
                    </div>
                </div>
            </div>
            
            ${pricing.lineItems && pricing.lineItems.length > 0 ? `
            <div class="line-items">
                <strong>📋 Procedure Breakdown:</strong>
                ${pricing.lineItems.map(item => {
                    const hasRetail = item.retailPrice !== undefined && item.retailPrice > 0;
                    const retailVsML = hasRetail ? (item.retailPrice - item.totalPayment) : 0;
                    
                    return `
                    <div class="line-item">
                        <div class="line-item-header">
                            <span class="procedure-code">${item.procedureCode}</span>
                            <span class="procedure-desc">${item.description}</span>
                        </div>
                        ${hasRetail ? `
                            <div class="retail-vs-ml">
                                <div class="retail-row">
                                    <span>Retail Price:</span>
                                    <span class="retail-amt">$${item.retailPrice.toFixed(2)}</span>
                                </div>
                                <div class="ml-row">
                                    <span>ML Predicted:</span>
                                    <span class="ml-amt">$${item.totalPayment.toFixed(2)}</span>
                                </div>
                                ${retailVsML > 0 ? `
                                <div class="savings-row">
                                    <span>💰 Savings:</span>
                                    <span class="savings">$${retailVsML.toFixed(2)}</span>
                                </div>
                                ` : ''}
                            </div>
                            <div class="line-item-pricing">
                                <div class="line-item-row">
                                    <span>Insurance Pays:</span>
                                    <span class="ins-amount">$${item.insurancePayment.toFixed(2)}</span>
                                </div>
                                <div class="line-item-row">
                                    <span>Patient Pays:</span>
                                    <span class="pat-amount">$${item.patientPayment.toFixed(2)}</span>
                                </div>
                            </div>
                        ` : `
                            <div class="line-item-pricing">
                                <div class="line-item-row">
                                    <span>Insurance:</span>
                                    <span class="ins-amount">$${item.insurancePayment.toFixed(2)}</span>
                                </div>
                                <div class="line-item-row">
                                    <span>Patient:</span>
                                    <span class="pat-amount">$${item.patientPayment.toFixed(2)}</span>
                                </div>
                                <div class="line-item-row total">
                                    <span>Total:</span>
                                    <span class="total-amount">$${item.totalPayment.toFixed(2)}</span>
                                </div>
                            </div>
                        `}
                    </div>
                    `;
                }).join('')}
            </div>
            ` : `
            <div class="procedure-codes">
                <strong>Procedure Codes:</strong>
                <div class="procedure-tags">
                    ${pricing.procedureCodesUsed.map(code => `<span class="procedure-tag">${code}</span>`).join('')}
                </div>
            </div>
            `}
            
            <div class="pricing-notes">
                <small>${pricing.pricingNotes || ''}</small>
            </div>
        `;
        
        this.hideLoading();
        contentDiv.style.display = 'block';
        
        // Make sure overlay is visible
        this.show();
        
        // Update timestamp
        const timestamp = this.overlay.querySelector('.ml-pricing-timestamp');
        if (timestamp) {
            timestamp.textContent = `Updated: ${new Date().toLocaleTimeString()}`;
        }
        
        console.log('✅ Overlay should now be visible');
    }
    
    /**
     * Show error
     */
    showError(message) {
        const errorDiv = this.overlay.querySelector('.ml-pricing-error');
        errorDiv.innerHTML = `
            <div class="error-message">
                <strong>⚠️ Pricing Error</strong>
                <p>${message}</p>
            </div>
        `;
        
        this.hideLoading();
        errorDiv.style.display = 'block';
    }
    
    /**
     * Show loading state
     */
    showLoading() {
        this.overlay.querySelector('.ml-pricing-loading').style.display = 'block';
        this.overlay.querySelector('.ml-pricing-content').style.display = 'none';
        this.overlay.querySelector('.ml-pricing-error').style.display = 'none';
    }
    
    /**
     * Hide loading state
     */
    hideLoading() {
        this.overlay.querySelector('.ml-pricing-loading').style.display = 'none';
    }
    
    /**
     * Show overlay
     */
    show() {
        if (this.overlay) {
            this.overlay.classList.add('visible');
            this.isVisible = true;
        }
    }
    
    /**
     * Hide overlay
     */
    hide() {
        if (this.overlay) {
            this.overlay.classList.remove('visible');
            this.isVisible = false;
        }
    }
    
    /**
     * Refresh pricing
     */
    async refresh() {
        this.showLoading();
        await pricingManager.getPricing();
    }
}

class PricingManager {
    constructor() {
        this.extractor = new OrderDataExtractor();
        this.overlay = new PricingOverlay();
    }
    
    /**
     * Initialize the pricing assistant
     */
    async init() {
        console.log('🚀 Claims Assistant ML Pricing - Initialized');
        console.log('💡 Waiting for GetOrderPricing API call...');
        
        // Create overlay (hidden initially)
        this.overlay.create();
        this.overlay.hide();
        
        // Don't get initial pricing - wait for API interception
        // The pricing will be triggered when GetOrderPricing is called
        
        // Watch for changes in the order
        this.watchForChanges();
    }
    
    /**
     * Get ML pricing from parsed Eyefinity response
     */
    async getPricingFromEyefinityData(enhancedOrderData, eyefinityData) {
        try {
            console.log('📡 Getting ML pricing for Eyefinity order...');
            
            // Ensure overlay exists
            if (!this.overlay.overlay) {
                this.overlay.create();
            }
            
            this.overlay.show();
            this.overlay.showLoading();
            
            // Call pricing API with the enhanced order data
            const response = await fetch(`${API_BASE_URL}/pricing/predict`, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify(enhancedOrderData)
            });
            
            if (!response.ok) {
                const errorText = await response.text();
                throw new Error(`API Error: ${response.status} - ${errorText}`);
            }
            
            const mlPricing = await response.json();
            console.log('✅ ML Pricing received:', mlPricing);
            
            // Enhance ML pricing with retail comparison and item mapping
            mlPricing.retailComparison = {
                totalRetail: enhancedOrderData.products.totalRetail,
                frameRetail: enhancedOrderData.products.frameRetail,
                lensRetail: enhancedOrderData.products.lensRetail,
                eyefinityItems: eyefinityData.Summary,
                mappedItems: enhancedOrderData.items
            };
            
            // Match ML line items with Eyefinity retail items
            if (mlPricing.lineItems && enhancedOrderData.items) {
                mlPricing.lineItems.forEach(mlItem => {
                    const eyefinityItem = enhancedOrderData.items.find(
                        ei => ei.procedureCode === mlItem.procedureCode
                    );
                    if (eyefinityItem) {
                        mlItem.retailPrice = eyefinityItem.retailPrice;
                        mlItem.eyefinityItemId = eyefinityItem.itemId;
                        mlItem.eyefinityItemName = eyefinityItem.itemName;
                    }
                });
            }
            
            // Show results with retail comparison
            this.overlay.showResults(mlPricing);
            
        } catch (error) {
            console.error('❌ ML Pricing error:', error);
            this.overlay.showError(error.message);
        }
    }
    
    /**
     * Get ML pricing from intercepted Eyefinity order data
     */
    async getPricingFromOrderData(orderData) {
        try {
            console.log('📡 Getting ML pricing for intercepted order data...');
            
            // Ensure overlay exists
            if (!this.overlay.overlay) {
                this.overlay.create();
            }
            
            this.overlay.show();
            this.overlay.showLoading();
            
            // Call pricing API with the intercepted order data
            const response = await fetch(`${API_BASE_URL}/pricing/predict`, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify(orderData)
            });
            
            if (!response.ok) {
                const errorText = await response.text();
                throw new Error(`API Error: ${response.status} - ${errorText}`);
            }
            
            const pricing = await response.json();
            console.log('✅ ML Pricing received:', pricing);
            
            // Show results
            this.overlay.showResults(pricing);
            
        } catch (error) {
            console.error('❌ ML Pricing error:', error);
            this.overlay.showError(error.message);
        }
    }
    
    /**
     * Get ML pricing for current order (fallback to extraction)
     */
    async getPricing() {
        try {
            // Extract order data
            const orderData = this.extractor.extractOrderData();
            
            if (!orderData) {
                this.overlay.showError('Unable to extract order data from page');
                return;
            }
            
            // Call pricing API
            console.log('📡 Requesting pricing from API...');
            const response = await fetch(`${API_BASE_URL}/pricing/predict`, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify(orderData)
            });
            
            if (!response.ok) {
                const errorText = await response.text();
                throw new Error(`API Error: ${response.status} - ${errorText}`);
            }
            
            const pricing = await response.json();
            console.log('✅ Pricing received:', pricing);
            
            // Show results
            this.overlay.showResults(pricing);
            
        } catch (error) {
            console.error('❌ Pricing error:', error);
            this.overlay.showError(error.message);
        }
    }
    
    /**
     * Watch for changes in the order form
     */
    watchForChanges() {
        // Watch for changes in key form fields
        const observer = new MutationObserver((mutations) => {
            // Debounce: only refresh pricing after 2 seconds of no changes
            clearTimeout(this.refreshTimer);
            this.refreshTimer = setTimeout(() => {
                console.log('🔄 Order changed, refreshing pricing...');
                this.getPricing();
            }, 2000);
        });
        
        // Observe the order form container
        const orderForm = document.querySelector('[id*="order"]') || document.body;
        observer.observe(orderForm, {
            childList: true,
            subtree: true,
            attributes: true,
            attributeFilter: ['value', 'checked']
        });
    }
}

// ============================================================================
// PROCEDURE CODE MAPPINGS - See procedureCodeMappings.js for full details
// ============================================================================

// ItemGroupId to V-Code mappings (Priority 1 - Most Specific)
const ITEM_GROUP_MAPPINGS = {
    460713: { code: 'V2020', description: 'Standard Frame' },
    197361: { code: 'V2500', description: 'Therapeutic CL' }, 2892587: { code: 'V2510', description: 'Spherical GP' },
    2892586: { code: 'V2511', description: 'Toric GP' }, 2892589: { code: 'V2512', description: 'Bifocal GP' },
    2892591: { code: 'V2513', description: 'Extended Wear GP' }, 197362: { code: 'V2520', description: 'Disposable CL' },
    197360: { code: 'V2520', description: 'Cosmetic CL' }, 2887210: { code: 'V2521', description: 'Toric CL' },
    3060360: { code: 'V2522', description: 'Multifocal CL' }, 4588938: { code: 'V2523', description: 'Extended Wear' },
    2865522: { code: 'V2531', description: 'Scleral CL' }, 2892594: { code: 'V2599', description: 'Other CL' },
    198833: { code: 'V2410', description: 'Aspheric Lenses' }, 197432: { code: 'V2781', description: 'Premium Progressive' },
    197438: { code: 'V2781', description: 'Standard Progressive' }, 201018: { code: 'V2781', description: 'Ultra Progressive A' },
    720858: { code: 'V2781', description: 'Ultra Progressive B' }, 1475529: { code: 'V2799', description: 'Near Variable Focus' },
    197392: { code: 'V2783', description: 'High Index' }, 197390: { code: 'V2740', description: 'Rose Tint' },
    1362: { code: 'V2745', description: 'Solid Tint' }, 1363: { code: 'V2745', description: 'Gradient Tint' },
    197291: { code: 'V2745', description: 'Double Gradient' }, 197292: { code: 'V2745', description: 'Other Tint' },
    2011324: { code: 'V2745', description: 'Lens Color' }, 1149986: { code: 'V2745', description: 'Solid Glass Tint' },
    197394: { code: 'V2744', description: 'Photochromic' }, 197393: { code: 'V2744', description: 'Transitions' },
    197430: { code: 'V2762', description: 'Polarized' }, 197363: { code: 'V2750', description: 'Standard AR' },
    197364: { code: 'V2750', description: 'Premium AR' }, 720652: { code: 'V2750', description: 'Ultra Premium AR A' },
    720653: { code: 'V2750', description: 'Ultra Premium AR B' }, 197442: { code: 'V2755', description: 'UV Protection' },
    2212141: { code: 'V2760', description: 'Scratch Coat' }, 197552: { code: 'V2761', description: 'Mirror Coat' }
};

// ItemId to V-Code mappings (Priority 2 - Specific Items)
const ITEM_ID_MAPPINGS = {
    'PL': { code: 'V2100', description: 'Single Vision - Plano' }, 'SV': { code: 'V2100', description: 'Single Vision' },
    'VspIofSv': { code: 'V2100', description: 'VSP Single Vision' }, 'DS': { code: 'V2200', description: 'Distance Single Vision' },
    'BF': { code: 'V2200', description: 'Bifocal' }, 'PG': { code: 'V2200', description: 'Progressive' },
    'LBF': { code: 'V2221', description: 'Lined Bifocal' }, 'TF': { code: 'V2300', description: 'Trifocal' },
    'FT35': { code: 'V2219', description: 'Flat Top 35' }, '7x35': { code: 'V2319', description: 'Flat Top 7x35' },
    'FT8X35': { code: 'V2319', description: 'Flat Top 8x35' }, 'P155': { code: 'V2782', description: 'Plastic 1.55' },
    'P156': { code: 'V2782', description: 'Plastic 1.56' }, 'P160': { code: 'V2782', description: 'Plastic 1.60' },
    'G160': { code: 'V2782', description: 'Glass 1.60' }, 'G170': { code: 'V2782', description: 'Glass 1.70' },
    'TVX': { code: 'V2782', description: 'Trivex' }, 'P166': { code: 'V2783', description: 'High Index 1.66' },
    'P167': { code: 'V2783', description: 'High Index 1.67' }, 'P170': { code: 'V2783', description: 'High Index 1.70' },
    'P174': { code: 'V2783', description: 'High Index 1.74' }, 'PLY': { code: 'V2784', description: 'Polycarbonate' },
    'DBLB28': { code: 'V2786', description: 'Double Bifocal 28' }, 'DBLD35': { code: 'V2786', description: 'Double Bifocal 35' },
    'FT10X35': { code: 'V2786', description: 'Flat Top 10x35' }, 'AR': { code: 'V2750', description: 'Anti-Reflective' },
    'SC': { code: 'V2760', description: 'Scratch Coat' }, 'GUV': { code: 'V2755', description: 'UV Protection' },
    'EDGEPLSH': { code: 'V2799', description: 'Edge Polish' }, 'EDGETNT': { code: 'V2799', description: 'Edge Tint' },
    'GROVRLFEE': { code: 'V2799', description: 'Rimless/Groove Fee' }, 'PRISM': { code: 'V2715', description: 'Prism' },
    'SLBOFF': { code: 'V2710', description: 'Slab Off' }, 'OCCLUD': { code: 'V2770', description: 'Occluding Lens' },
    'OVERSIZE': { code: 'V2780', description: 'Oversize Lens' }
};

/**
 * Map Eyefinity items to procedure codes using 3-tier priority system
 * Priority 1: ItemGroupId (most specific) → Priority 2: ItemId → Priority 3: Pattern matching
 */
function mapEyefinityItemToProcedureCode(item) {
    const itemId = (item.ItemId || '').toString().trim();
    const itemNum = (item.ItemNum || '').toString().trim();
    const itemGroupId = item.ItemGroupId || item.ItemGroupID || null;
    const itemName = (item.ItemName || '').toLowerCase();
    const itemType = item.ItemType || item.ItemTypeId;
    const retail = item.RetailPrice || 0;
    
    // Priority 1: Check ItemGroupId (most specific)
    if (itemGroupId && ITEM_GROUP_MAPPINGS[itemGroupId]) {
        const mapping = ITEM_GROUP_MAPPINGS[itemGroupId];
        return { code: mapping.code, description: mapping.description, retail };
    }
    
    // Priority 2: Check ItemId or ItemNum
    if (itemId && ITEM_ID_MAPPINGS[itemId]) {
        const mapping = ITEM_ID_MAPPINGS[itemId];
        return { code: mapping.code, description: mapping.description, retail };
    }
    
    // Try ItemNum (extract code after ItemType prefix: "9 BF" → "BF")
    if (itemNum) {
        const parts = itemNum.split(' ');
        if (parts.length === 2 && ITEM_ID_MAPPINGS[parts[1]]) {
            const mapping = ITEM_ID_MAPPINGS[parts[1]];
            return { code: mapping.code, description: mapping.description, retail };
        }
    }
    
    // Priority 3: Pattern matching fallback
    return mapByItemTypeAndName(itemType, itemName, item);
}

/**
 * Fallback pattern matching by ItemType and ItemName
 */
function mapByItemTypeAndName(itemType, itemName, item) {
    const retail = item.RetailPrice || 0;
    
    if (itemType === 1 || item.IsFrame) return { code: 'V2020', description: 'Frames', retail };
    
    if (itemType === 9 || item.IsLens) {
        if (itemName.includes('single vision') || itemName.includes('plano')) return { code: 'V2100', description: 'Single Vision', retail };
        if (itemName.includes('bifocal')) return { code: 'V2200', description: 'Bifocal', retail };
        if (itemName.includes('progressive')) return { code: 'V2781', description: 'Progressive', retail };
        if (itemName.includes('trifocal')) return { code: 'V2300', description: 'Trifocal', retail };
    }
    
    if (itemType === 10) {
        if (itemName.includes('polycarbonate')) return { code: 'V2784', description: 'Polycarbonate', retail };
        if (itemName.includes('high index') || itemName.includes('hi-index')) return { code: 'V2783', description: 'High Index', retail };
        if (itemName.includes('glass')) return { code: 'V2782', description: 'Glass', retail };
    }
    
    if (itemType === 11) {
        if (itemName.includes('progressive')) return { code: 'V2781', description: 'Progressive', retail };
        if (itemName.includes('aspheric')) return { code: 'V2410', description: 'Aspheric', retail };
    }
    
    if (itemType === 12) {
        if (itemName.includes('photochromic') || itemName.includes('transitions')) return { code: 'V2744', description: 'Photochromic', retail };
        if (itemName.includes('polaroid') || itemName.includes('polarized')) return { code: 'V2762', description: 'Polarized', retail };
        if (itemName.includes('anti-reflect') || itemName.includes('ar')) return { code: 'V2750', description: 'AR Coating', retail };
    }
    
    if (itemType === 13) {
        if (itemName.includes('gradient') || itemName.includes('tint')) return { code: 'V2745', description: 'Tint', retail };
    }
    
    if (itemType === 14) return { code: 'V2799', description: 'Edge Treatment', retail };
    
    if (itemType === 15) {
        if (itemName.includes('uv')) return { code: 'V2755', description: 'UV Protection', retail };
        if (itemName.includes('scratch')) return { code: 'V2760', description: 'Scratch Resistant', retail };
        if (itemName.includes('mirror')) return { code: 'V2761', description: 'Mirror Coating', retail };
        if (itemName.includes('ar')) return { code: 'V2750', description: 'AR Coating', retail };
    }
    
    if (itemType === 16) {
        if (itemName.includes('prism')) return { code: 'V2715', description: 'Prism', retail };
        return { code: 'V2799', description: 'Miscellaneous', retail };
    }
    
    if (itemType === 17) {
        if (itemName.includes('therapeutic')) return { code: 'V2500', description: 'Therapeutic CL', retail };
        if (itemName.includes('extended wear') || itemName.includes('exwear')) return { code: 'V2523', description: 'Extended Wear CL', retail };
        if (itemName.includes('disposable')) return { code: 'V2520', description: 'Disposable CL', retail };
        if (itemName.includes('multifocal')) return { code: 'V2522', description: 'Multifocal CL', retail };
        if (itemName.includes('toric')) return { code: 'V2521', description: 'Toric CL', retail };
        return { code: 'V2501', description: 'Contact Lens', retail };
    }
    
    return null;
}

/**
 * Parse Eyefinity GetOrderPricing response into structured order data
 */
function parseEyefinityResponse(eyefinityData, originalRequest) {
    const details = eyefinityData.Details || [];
    const summary = eyefinityData.Summary || [];
    
    // Extract items with retail prices and map to procedure codes
    const items = [];
    const products = {
        hasFrame: false,
        hasSingleVision: false,
        hasProgressive: false,
        hasBifocal: false,
        hasPolycarbonate: false,
        hasAR: false,
        hasPhotochromic: false,
        frameRetail: 0,
        lensRetail: 0,
        totalRetail: 0
    };
    
    // Process details to extract items (skip group headers and totals)
    details.forEach(item => {
        if (item.IsGroupHeaderLine || item.IsTotalLine) return;
        
        const itemName = (item.ItemName || '').toLowerCase();
        
        // Track product features
        if (item.IsFrame) products.hasFrame = true;
        if (item.IsLens) {
            if (itemName.includes('single vision')) products.hasSingleVision = true;
            if (itemName.includes('progressive')) products.hasProgressive = true;
            if (itemName.includes('bifocal')) products.hasBifocal = true;
        }
        if (itemName.includes('polycarbonate')) products.hasPolycarbonate = true;
        if (itemName.includes('anti-reflect') || itemName.includes('ar coat')) products.hasAR = true;
        if (itemName.includes('photochromic') || itemName.includes('transitions')) products.hasPhotochromic = true;
        
        // Accumulate retail by category
        if (item.RetailPrice > 0) {
            if (item.IsFrame) products.frameRetail += item.RetailPrice;
            else if (item.IsLens) products.lensRetail += item.RetailPrice;
            products.totalRetail += item.RetailPrice;
        }
        
        // Map to procedure code
        const mapping = mapEyefinityItemToProcedureCode(item);
        if (mapping) {
            items.push({
                itemId: item.ItemId,
                itemName: item.ItemName,
                lineNumber: item.LineNumber,
                procedureCode: mapping.code,
                description: mapping.description,
                retailPrice: mapping.retail,
                serviceDescription: item.ServiceDescription
            });
        }
    });
    
    console.log('📋 Mapped items to procedure codes:', items);
    
    // Extract insurance info from page
    const extractor = new OrderDataExtractor();
    const insuranceInfo = extractor.extractInsuranceInfo();
    
    // Build enhanced order data
    return {
        officeExternalId: originalRequest?.OfficeExternalId || originalRequest?.officeExternalId || "936",
        patientInternalId: originalRequest?.PatientInternalId || originalRequest?.patientInternalId || 0,
        eligibilityId: originalRequest?.PreliminaryEligibilityInternalId || originalRequest?.preliminaryEligibilityInternalId || 0,
        orderType: "E", // Eyeglass
        carrierName: insuranceInfo.carrierName,
        planName: insuranceInfo.planName,
        eyefinityDetails: eyefinityData,
        items: items,
        products: products,
        summary: summary,
        eyeglassDetail: {
            eyeglassOrderType: products.hasFrame && products.hasSingleVision ? 1 : (products.hasFrame ? 2 : 3),
            hasProgressiveLens: products.hasProgressive,
            hasBifocalLens: products.hasBifocal,
            hasAntiReflectiveCoating: products.hasAR,
            hasPolycarbonate: products.hasPolycarbonate,
            hasPhotochromicLens: products.hasPhotochromic,
            frameRetail: products.frameRetail,
            lensRetail: products.lensRetail
        }
    };
}

// Intercept XMLHttpRequest (Eyefinity uses XHR, not fetch!)
const originalXHROpen = XMLHttpRequest.prototype.open;
const originalXHRSend = XMLHttpRequest.prototype.send;

XMLHttpRequest.prototype.open = function(method, url, ...rest) {
    this._url = url;
    this._method = method;
    return originalXHROpen.apply(this, [method, url, ...rest]);
};

XMLHttpRequest.prototype.send = function(body) {
    // Debug: Log ALL XHR requests to see what we're missing
    if (this._url) {
        console.log('🔍 XHR Request:', this._method, this._url.substring(0, 100));
    }
    
    if (this._url && this._url.includes('/OrderPricing/GetOrderPricing')) {
        console.log('🎯 Intercepted XHR GetOrderPricing API call:', this._url);
        console.log('📋 Request method:', this._method);
        console.log('📦 Request body:', body);
        
        // Parse request body
        let orderRequest = null;
        if (body) {
            try {
                orderRequest = JSON.parse(body);
                console.log('📦 Parsed request:', orderRequest);
            } catch (e) {
                console.error('❌ Failed to parse request body:', e);
            }
        }
        
        // Capture the response
        this.addEventListener('load', async function() {
            try {
                console.log('✅ GetOrderPricing XHR Response status:', this.status);
                
                if (this.status === 200) {
                    const eyefinityData = JSON.parse(this.responseText);
                    console.log('✅ GetOrderPricing Response:', eyefinityData);
                    
                    // Parse and process the response
                    if (eyefinityData && eyefinityData.Summary) {
                        const enhancedOrderData = parseEyefinityResponse(eyefinityData, orderRequest);
                        console.log('📊 Enhanced Order Data:', enhancedOrderData);
                        
                        // Wait for pricingManager to be ready, then trigger ML pricing
                        const waitForManager = setInterval(() => {
                            if (window.pricingManager) {
                                clearInterval(waitForManager);
                                console.log('🚀 Triggering ML pricing with Eyefinity data...');
                                window.pricingManager.getPricingFromEyefinityData(enhancedOrderData, eyefinityData);
                            }
                        }, 100);
                        
                        // Timeout after 5 seconds
                        setTimeout(() => {
                            clearInterval(waitForManager);
                            if (!window.pricingManager) {
                                console.error('❌ pricingManager not ready after 5 seconds');
                            }
                        }, 5000);
                    }
                } else {
                    console.warn('⚠️ GetOrderPricing failed with status:', this.status);
                }
            } catch (error) {
                console.error('❌ Error processing XHR response:', error);
            }
        });
    }
    
    return originalXHRSend.apply(this, arguments);
};

// Also intercept fetch requests (backup, in case they use both)
const originalFetch = window.fetch;
window.fetch = async function(...args) {
    const [url, options] = args;
    
    // Check if this is the GetOrderPricing API call
    if (url && url.includes('/OrderPricing/GetOrderPricing')) {
        console.log('🎯 Intercepted GetOrderPricing API call:', url);
        console.log('📋 Request options:', options);
        
        // Call the original fetch
        const response = await originalFetch.apply(this, args);
        
        // Clone the response so we can read it
        const clonedResponse = response.clone();
        
        try {
            // Get the order data from the request body if it's a POST/PUT
            let orderData = null;
            
            if (options && options.body) {
                console.log('📦 Raw request body:', options.body);
                try {
                    orderData = JSON.parse(options.body);
                    console.log('📦 Parsed Order Data:', orderData);
                } catch (e) {
                    console.error('❌ Failed to parse request body:', e);
                }
            }
            
            // Also try to read the response (even if it errored)
            let eyefinityPricingData = null;
            if (response.ok) {
                try {
                    eyefinityPricingData = await clonedResponse.json();
                    console.log('✅ GetOrderPricing Response:', eyefinityPricingData);
                    
                    // Parse Eyefinity response to extract order details
                    if (eyefinityPricingData && eyefinityPricingData.Summary) {
                        const enhancedOrderData = parseEyefinityResponse(eyefinityPricingData, orderData);
                        console.log('📊 Enhanced Order Data:', enhancedOrderData);
                        
                        // Trigger ML pricing with enhanced data
                        if (window.pricingManager) {
                            console.log('🚀 Triggering ML pricing with Eyefinity data...');
                            await window.pricingManager.getPricingFromEyefinityData(enhancedOrderData, eyefinityPricingData);
                        }
                    }
                } catch (e) {
                    console.log('⚠️ Could not parse response as JSON:', e);
                }
            } else {
                console.warn('⚠️ GetOrderPricing failed with status:', response.status);
                try {
                    const errorText = await clonedResponse.text();
                    console.log('❌ Error response:', errorText);
                } catch (e) {
                    console.log('Could not read error response');
                }
                
                // Even if Eyefinity failed, try ML pricing with request data
                if (orderData && window.pricingManager) {
                    console.log('🚀 Triggering ML pricing with request data (Eyefinity failed)...');
                    await window.pricingManager.getPricingFromOrderData(orderData);
                }
            }
        } catch (error) {
            console.error('❌ Error processing GetOrderPricing:', error);
        }
        
        return response;
    }
    
    // For all other requests, just pass through
    return originalFetch.apply(this, args);
};

// Listen for pricing events from MAIN world interceptor
window.addEventListener('eyefinity-pricing-response', async (event) => {
    console.log('📨 Received pricing event from MAIN world:', event.detail);
    
    const { request, response } = event.detail;
    
    if (response && response.Summary) {
        const enhancedOrderData = parseEyefinityResponse(response, request);
        console.log('📊 Enhanced Order Data:', enhancedOrderData);
        
        // Wait for pricingManager to be ready
        const waitForManager = setInterval(() => {
            if (window.pricingManager) {
                clearInterval(waitForManager);
                console.log('🚀 Triggering ML pricing with Eyefinity data...');
                window.pricingManager.getPricingFromEyefinityData(enhancedOrderData, response);
            }
        }, 100);
        
        // Timeout after 5 seconds
        setTimeout(() => {
            clearInterval(waitForManager);
            if (!window.pricingManager) {
                console.error('❌ pricingManager not ready after 5 seconds');
            }
        }, 5000);
    }
});

console.log('🎯 Claims Assistant - Listening for pricing events from MAIN world');

// Initialize UI when DOM is ready
async function initPricing() {
    console.log('💡 Claims Assistant - Initializing UI...');
    window.pricingManager = new PricingManager();
    window.pricingManager.init();
}

// Wait for DOM to be ready before creating overlay
if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', initPricing);
} else if (document.readyState === 'interactive' || document.readyState === 'complete') {
    // DOM already ready
    initPricing();
} else {
    // Fallback: wait a bit
    setTimeout(initPricing, 500);
}

// Make it accessible from console for debugging
console.log('💡 Claims Assistant loaded. Use window.pricingManager to interact (after DOM ready).');
