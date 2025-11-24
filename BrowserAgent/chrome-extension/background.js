// Background service worker
console.log('AI Claims Assistant background service initialized');

// Update stats
chrome.storage.local.get(['todayCount', 'totalCount', 'lastDate'], (result) => {
    const today = new Date().toDateString();
    
    if (result.lastDate !== today) {
        // Reset daily count
        chrome.storage.local.set({ 
            todayCount: 0, 
            lastDate: today 
        });
    }
});

// Listen for messages from content script
chrome.runtime.onMessage.addListener((request, sender, sendResponse) => {
    if (request.type === 'ANALYSIS_COMPLETE') {
        // Increment counters
        chrome.storage.local.get(['todayCount', 'totalCount'], (result) => {
            chrome.storage.local.set({
                todayCount: (result.todayCount || 0) + 1,
                totalCount: (result.totalCount || 0) + 1
            });
        });
        
        // Show notification
        chrome.notifications.create({
            type: 'basic',
            iconUrl: 'icons/icon128.png',
            title: 'AI Analysis Complete',
            message: `Found ${request.recommendationCount} recommendations`
        });
    }
    
    return true;
});
