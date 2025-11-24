# Claims Assistant - Configuration Guide

## Multi-URL Support

The Claims Assistant browser extension now works with **any Eyefinity subdomain** automatically!

### ✅ Supported URLs

The extension will automatically activate on any of these patterns:

- `https://visionworks-st.eyefinity.com/Patient/EyeglassOrder*`
- `https://pm-ci.eyefinity.com/EPM/Patient/EyeglassOrder*`
- `https://your-practice.eyefinity.com/*/Patient/EyeglassOrder*`
- Any other `*.eyefinity.com` subdomain with Eyeglass Order pages

### 📡 API Endpoint Configuration

You can configure the Dashboard API endpoint without editing code:

#### **Option 1: Via Extension Popup (Recommended)**

1. Click the **Claims Assistant** extension icon in your browser toolbar
2. Scroll down to **⚙️ Settings**
3. Enter your API URL in the **API Endpoint URL** field:
   - **Development**: `http://localhost:5033/api`
   - **Production**: `https://your-server.com/api`
   - **Cloud**: `https://claims-api.yourdomain.com/api`
4. Click **💾 Save Settings**
5. Reload your Eyefinity order page to apply changes

#### **Option 2: Via Chrome DevTools**

```javascript
// Open DevTools Console (F12) and run:
chrome.storage.sync.set({ apiBaseUrl: 'https://your-api-url.com/api' }, () => {
  console.log('API URL saved!');
});
```

### 🔧 Configuration Examples

#### **Local Development**
```
API URL: http://localhost:5033/api
```

#### **Internal Server**
```
API URL: http://192.168.1.100:5033/api
```

#### **Cloud Deployment**
```
API URL: https://claims-api.yourcompany.com/api
```

#### **Azure/AWS**
```
API URL: https://claimsml.azurewebsites.net/api
API URL: https://abcd1234.execute-api.us-east-1.amazonaws.com/api
```

### 🚀 Quick Start

1. **Install Extension**
   - Open `chrome://extensions`
   - Enable Developer Mode
   - Click "Load unpacked"
   - Select `/BrowserExtension` folder

2. **Configure API URL** (if not using localhost)
   - Click extension icon
   - Update API URL in settings
   - Save settings

3. **Navigate to Eyefinity**
   - Log in to any Eyefinity instance
   - Open an Eyeglass Order page
   - Extension will activate automatically!

### 🔍 Troubleshooting

#### Extension Not Activating

**Check URL Pattern:**
- Extension only works on pages with `/Patient/EyeglassOrder` in the URL
- Verify you're on an order page, not the patient list or dashboard

**Reload Extension:**
```
1. Go to chrome://extensions
2. Find "Claims Assistant"
3. Click the reload icon 🔄
4. Refresh your Eyefinity page
```

#### API Connection Failed

**Verify API URL:**
1. Click extension icon
2. Check API URL in settings
3. Test URL in browser (should return API info or 404, not connection error)

**Check CORS:**
- Dashboard API must allow requests from `*.eyefinity.com`
- Add to `Program.cs`:
```csharp
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowEyefinity", policy =>
    {
        policy.WithOrigins("https://*.eyefinity.com")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});
```

**Test Connection:**
```javascript
// Open DevTools Console on Eyefinity page
fetch('http://localhost:5033/api/pricing/test')
  .then(r => r.json())
  .then(d => console.log('✅ API Connected:', d))
  .catch(e => console.error('❌ API Error:', e));
```

### 📋 Default Settings

| Setting | Default Value | Description |
|---------|---------------|-------------|
| API Base URL | `http://localhost:5033/api` | Dashboard API endpoint |
| Supported Domains | `*.eyefinity.com` | All Eyefinity subdomains |
| Order Page Pattern | `/Patient/EyeglassOrder*` | Activates on order pages |

### 🔐 Security Notes

- API URL is stored in Chrome sync storage (encrypted)
- Extension only injects on Eyefinity domains
- No credentials are stored in the extension
- All API communication uses HTTPS in production

### 📝 Environment-Specific Setup

#### **Development Team**
Each developer can use their local API:
```
API URL: http://localhost:5033/api
```

#### **QA/Testing**
Point to staging server:
```
API URL: https://claims-staging.company.com/api
```

#### **Production**
Point to production server:
```
API URL: https://claims-prod.company.com/api
```

### 🎯 Best Practices

1. **Use HTTPS in production** - Never use `http://` for production APIs
2. **Keep URLs consistent** - Use the same URL across all team members
3. **Document your setup** - Share API URLs with the team
4. **Test before deploying** - Verify API connectivity before rolling out

### 🆘 Support

If the extension isn't working on your Eyefinity instance:

1. **Check Console Logs**
   - Open DevTools (F12)
   - Look for Claims Assistant messages
   - Share error messages with support

2. **Verify URL Pattern**
   - Your Eyefinity URL should include `/Patient/EyeglassOrder`
   - Report if your URL pattern is different

3. **Test with localhost first**
   - Ensure basic functionality works
   - Then troubleshoot network/API issues

---

**Your extension now works with any Eyefinity login URL! 🎉**
