// Popup script
document.addEventListener('DOMContentLoaded', async () => {
    checkMLService();
    loadStats();
    
    document.getElementById('dashboardBtn').addEventListener('click', () => {
        chrome.tabs.create({ url: 'http://localhost:5002/dashboard' });
    });
    
    document.getElementById('settingsBtn').addEventListener('click', () => {
        alert('Settings coming soon!');
    });
});

async function checkMLService() {
    const statusDot = document.getElementById('statusDot');
    const statusText = document.getElementById('statusText');
    
    try {
        const response = await fetch('http://localhost:5000/health', {
            method: 'GET',
            timeout: 3000
        });
        
        if (response.ok) {
            statusDot.className = 'status-dot active';
            statusText.textContent = 'Connected';
        } else {
            throw new Error('Service unavailable');
        }
    } catch (error) {
        statusDot.className = 'status-dot inactive';
        statusText.textContent = 'Disconnected';
    }
}

function loadStats() {
    // Get stats from storage
    chrome.storage.local.get(['todayCount', 'totalCount'], (result) => {
        document.getElementById('todayCount').textContent = result.todayCount || 0;
        document.getElementById('totalCount').textContent = result.totalCount || 0;
    });
}
