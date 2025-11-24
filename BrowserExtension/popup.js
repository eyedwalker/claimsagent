// Popup script for Claims Assistant extension

document.addEventListener('DOMContentLoaded', async () => {
    const statusDiv = document.getElementById('status');
    const refreshBtn = document.getElementById('refreshBtn');
    const apiUrlInput = document.getElementById('apiUrl');
    const saveBtn = document.getElementById('saveBtn');
    
    // Load saved API URL from storage
    chrome.storage.sync.get(['apiBaseUrl'], function(result) {
        if (result.apiBaseUrl) {
            apiUrlInput.value = result.apiBaseUrl;
        }
    });
    
    // Check if we're on an Eyefinity page
    const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
    
    if (tab.url && tab.url.includes('eyefinity.com')) {
        if (tab.url.includes('/EyeglassOrder')) {
            statusDiv.className = 'status success';
            statusDiv.textContent = '✅ Active on Eyeglass Order Page';
        } else {
            statusDiv.className = 'status warning';
            statusDiv.textContent = '⚠️ Navigate to an order page to see pricing';
        }
    } else {
        statusDiv.className = 'status error';
        statusDiv.textContent = '❌ Not on Eyefinity - Extension inactive';
        refreshBtn.disabled = true;
    }
    
    // Save settings button handler
    saveBtn.addEventListener('click', () => {
        const apiUrl = apiUrlInput.value.trim() || 'http://localhost:5033/api';
        
        chrome.storage.sync.set({ apiBaseUrl: apiUrl }, function() {
            statusDiv.className = 'status success';
            statusDiv.textContent = '✅ Settings saved! Reload the page to apply.';
            
            setTimeout(() => {
                if (tab.url && tab.url.includes('eyefinity.com')) {
                    if (tab.url.includes('/EyeglassOrder')) {
                        statusDiv.className = 'status success';
                        statusDiv.textContent = '✅ Active on Eyeglass Order Page';
                    }
                }
            }, 2000);
        });
    });
    
    // Refresh button handler
    refreshBtn.addEventListener('click', async () => {
        refreshBtn.textContent = '🔄 Refreshing...';
        refreshBtn.disabled = true;
        
        try {
            await chrome.tabs.sendMessage(tab.id, { action: 'refresh' });
            statusDiv.className = 'status success';
            statusDiv.textContent = '✅ Pricing refreshed!';
        } catch (error) {
            statusDiv.className = 'status error';
            statusDiv.textContent = '❌ Failed to refresh';
        } finally {
            setTimeout(() => {
                refreshBtn.textContent = '🔄 Refresh Pricing';
                refreshBtn.disabled = false;
            }, 1000);
        }
    });
});

// Listen for messages from content script
chrome.runtime.onMessage.addListener((request, sender, sendResponse) => {
    if (request.action === 'pricingUpdate') {
        console.log('Pricing updated:', request.data);
    }
});
