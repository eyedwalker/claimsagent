// This script runs in the MAIN world (same as page JavaScript)
// It intercepts XHR BEFORE Angular loads

console.log('🎯 Interceptor running in MAIN world');

// Store original XMLHttpRequest methods
const OriginalXHR = window.XMLHttpRequest;
const originalOpen = OriginalXHR.prototype.open;
const originalSend = OriginalXHR.prototype.send;

// Override XMLHttpRequest
window.XMLHttpRequest = function() {
    const xhr = new OriginalXHR();
    
    // Store original methods on this instance
    const origOpen = xhr.open;
    const origSend = xhr.send;
    
    // Override open to capture URL
    xhr.open = function(method, url, ...args) {
        this._interceptedUrl = url;
        this._interceptedMethod = method;
        console.log('🔍 MAIN XHR Open:', method, url.substring(0, 100));
        return origOpen.apply(this, [method, url, ...args]);
    };
    
    // Override send to capture body and response
    xhr.send = function(body) {
        if (this._interceptedUrl && this._interceptedUrl.includes('/OrderPricing/GetOrderPricing')) {
            console.log('🎯 CAUGHT GetOrderPricing!', this._interceptedUrl);
            console.log('📦 Request body:', body);
            
            // Capture response
            this.addEventListener('load', function() {
                console.log('✅ GetOrderPricing Response:', this.status);
                if (this.status === 200) {
                    try {
                        const data = JSON.parse(this.responseText);
                        console.log('📊 Response data:', data);
                        
                        // Send to content script via postMessage (crosses MAIN/ISOLATED world boundary)
                        const message = {
                            type: 'eyefinity-pricing-response',
                            request: body ? JSON.parse(body) : null,
                            response: data
                        };
                        
                        console.log('📤 Posting message to content script...');
                        window.postMessage(message, '*');
                        console.log('📤 Message posted!');
                    } catch (e) {
                        console.error('❌ Parse error:', e);
                    }
                }
            });
        }
        
        return origSend.apply(this, arguments);
    };
    
    return xhr;
};

// Copy static properties
Object.setPrototypeOf(window.XMLHttpRequest.prototype, OriginalXHR.prototype);
window.XMLHttpRequest.DONE = OriginalXHR.DONE;
window.XMLHttpRequest.HEADERS_RECEIVED = OriginalXHR.HEADERS_RECEIVED;
window.XMLHttpRequest.LOADING = OriginalXHR.LOADING;
window.XMLHttpRequest.OPENED = OriginalXHR.OPENED;
window.XMLHttpRequest.UNSENT = OriginalXHR.UNSENT;

console.log('✅ XHR interceptor installed in MAIN world');
