"""
Quick proxy to route browser extension calls to new carrier-specific service
Extension calls: localhost:5033/api/pricing/predict
This proxies to: localhost:5001/api/predict/eyefinity
"""

from flask import Flask, request, jsonify
from flask_cors import CORS
import requests

app = Flask(__name__)
CORS(app)  # Enable CORS for browser extension

CARRIER_SERVICE_URL = "http://localhost:5001/api/predict/eyefinity"

@app.route('/api/pricing/predict', methods=['POST', 'OPTIONS'])
def proxy_predict():
    """Proxy extension requests to new carrier-specific service"""
    if request.method == 'OPTIONS':
        return '', 200
    
    try:
        # Get request data from extension
        extension_data = request.get_json()
        
        if not extension_data:
            print("❌ No data received")
            return jsonify({"error": "No data provided"}), 400
        
        print(f"📥 Received: carrier={extension_data.get('carrierName', 'unknown')}, items={len(extension_data.get('items', []))}")
        
        # Transform to new API format if needed
        new_format = {
            "carrier_name": extension_data.get('carrierName', 'VSP'),
            "plan_name": extension_data.get('planName', 'Unknown'),
            "patient_age": extension_data.get('patientAge', 40),
            "patient_sex": extension_data.get('patientSex', 'U'),
            "order_url": extension_data.get('orderUrl', ''),
            "items": extension_data.get('items', [])
        }
        
        if not new_format['items']:
            print("❌ No items in request")
            return jsonify({"error": "No items provided"}), 400
        
        # Forward to new service
        response = requests.post(CARRIER_SERVICE_URL, json=new_format, timeout=10)
        
        if response.status_code == 200:
            result = response.json()
            print(f"✅ Got prediction: ${result['totals']['total_insurance_benefit']}")
            return jsonify(result), 200
        else:
            print(f"❌ Error from carrier service: {response.status_code}")
            return jsonify({"error": response.text}), response.status_code
            
    except Exception as e:
        import traceback
        print(f"❌ Proxy error: {e}")
        print(traceback.format_exc())
        return jsonify({"error": str(e)}), 500

@app.route('/api/health', methods=['GET'])
def health():
    """Health check"""
    return jsonify({"status": "proxy_healthy", "forwarding_to": CARRIER_SERVICE_URL})

if __name__ == '__main__':
    print("="*70)
    print("  PROXY SERVICE - Extension → Carrier-Specific Models")
    print("="*70)
    print("\n✓ Listening on: http://localhost:5033")
    print("✓ Forwarding to: http://localhost:5001/api/predict/eyefinity")
    print("\n" + "="*70 + "\n")
    
    app.run(host='0.0.0.0', port=5033, debug=False)
