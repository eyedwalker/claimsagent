// Background service worker for Claims Assistant

// Installation handler
chrome.runtime.onInstalled.addListener((details) => {
    console.log('Claims Assistant installed:', details.reason);
    
    if (details.reason === 'install') {
        // First install
        console.log('Welcome to Claims Assistant!');
    } else if (details.reason === 'update') {
        // Extension updated
        console.log('Claims Assistant updated to version', chrome.runtime.getManifest().version);
    }
});

// Listen for messages from content scripts
chrome.runtime.onMessage.addListener((request, sender, sendResponse) => {
    if (request.action === 'pricingUpdate') {
        console.log('Pricing update from tab', sender.tab?.id, ':', request.data);
        
        // Could store pricing data, show badge, etc.
        if (request.data && request.data.estimatedTotalPayment) {
            // Update badge with total amount
            const total = Math.round(request.data.estimatedTotalPayment);
            chrome.action.setBadgeText({
                text: `$${total}`,
                tabId: sender.tab?.id
            });
            chrome.action.setBadgeBackgroundColor({
                color: '#667eea',
                tabId: sender.tab?.id
            });
        }
    }
    
    return true; // Keep message channel open for async response
});

// Tab update listener - clear badge when leaving Eyefinity pages
chrome.tabs.onUpdated.addListener((tabId, changeInfo, tab) => {
    if (changeInfo.status === 'complete') {
        if (!tab.url || !tab.url.includes('eyefinity.com')) {
            chrome.action.setBadgeText({ text: '', tabId: tabId });
        }
    }
});

console.log('Claims Assistant background service worker ready');
