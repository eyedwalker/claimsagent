// Minimal test content script
console.log('🧪 TEST CONTENT SCRIPT LOADED SUCCESSFULLY');

window.addEventListener('message', (event) => {
    console.log('🧪 TEST: Message received:', event.data?.type);
    
    if (event.data?.type === 'eyefinity-pricing-response') {
        console.log('🧪 TEST: Got pricing response!', event.data);
        alert('✅ Message received! Extension is working!');
    }
});

console.log('🧪 TEST: Listener registered');
