// This script runs in the page's main world to intercept API calls
(function() {
    console.log('🔌 API interceptor injected into page context');
    
    // Intercept fetch calls
    const originalFetch = window.fetch;
    window.fetch = async function(...args) {
        const response = await originalFetch.apply(this, args);
        const clonedResponse = response.clone();
        
        try {
            const url = args[0];
            if (typeof url === 'string' && url.includes('/api/claims/')) {
                const data = await clonedResponse.json();
                console.log('✅ INTERCEPTED CLAIM API (fetch):', url);
                console.log('📦 Claim data:', data);
                
                // Store in window for content script to access
                window.__claimApiData__ = {
                    url: url,
                    data: data,
                    timestamp: new Date().toISOString()
                };
                
                // Dispatch custom event
                window.dispatchEvent(new CustomEvent('claimDataIntercepted', {
                    detail: window.__claimApiData__
                }));
            }
        } catch (e) {
            // Not JSON or failed to parse
        }
        
        return response;
    };
    
    // Intercept XMLHttpRequest
    const originalXHROpen = XMLHttpRequest.prototype.open;
    const originalXHRSend = XMLHttpRequest.prototype.send;
    
    XMLHttpRequest.prototype.open = function(method, url, ...rest) {
        this._url = url;
        return originalXHROpen.apply(this, [method, url, ...rest]);
    };
    
    XMLHttpRequest.prototype.send = function(...args) {
        this.addEventListener('load', function() {
            if (this._url && this._url.includes('/api/claims/')) {
                try {
                    const data = JSON.parse(this.responseText);
                    console.log('✅ INTERCEPTED CLAIM API (XHR):', this._url);
                    console.log('📦 Claim data:', data);
                    
                    // Store in window for content script to access
                    window.__claimApiData__ = {
                        url: this._url,
                        data: data,
                        timestamp: new Date().toISOString()
                    };
                    
                    // Dispatch custom event
                    window.dispatchEvent(new CustomEvent('claimDataIntercepted', {
                        detail: window.__claimApiData__
                    }));
                } catch (e) {
                    // Not JSON
                }
            }
        });
        
        return originalXHRSend.apply(this, args);
    };
    
    console.log('✓ API interceptor installed successfully');
})();
