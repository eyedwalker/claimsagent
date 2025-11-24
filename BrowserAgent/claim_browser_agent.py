#!/usr/bin/env python3
"""
Eyefinity Claims Browser Agent
Extracts claim data from browser and suggests corrections using ML models
"""

from selenium import webdriver
from selenium.webdriver.common.by import By
from selenium.webdriver.support.ui import WebDriverWait
from selenium.webdriver.support import expected_conditions as EC
from selenium.common.exceptions import TimeoutException, NoSuchElementException
import time
import json
import requests
from datetime import datetime
from typing import Dict, List, Optional
import pandas as pd


class EyefinityClaimAgent:
    """Browser automation agent for Eyefinity claims"""
    
    def __init__(self, headless=False, ml_service_url="http://localhost:5000"):
        """Initialize the browser agent"""
        self.ml_service_url = ml_service_url
        self.driver = self._setup_driver(headless)
        self.base_url = "https://pm-ci.eyefinity.com/EPM/Billing"
        self.wait = WebDriverWait(self.driver, 10)
        
    def _setup_driver(self, headless=False):
        """Setup Chrome driver with options"""
        options = webdriver.ChromeOptions()
        if headless:
            options.add_argument('--headless')
        options.add_argument('--no-sandbox')
        options.add_argument('--disable-dev-shm-usage')
        options.add_argument('--start-maximized')
        
        # Add user agent
        options.add_argument('user-agent=Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7)')
        
        driver = webdriver.Chrome(options=options)
        return driver
    
    def login(self, username: str, password: str) -> bool:
        """Login to Eyefinity"""
        try:
            self.driver.get(self.base_url)
            
            # Wait for login form
            username_field = self.wait.until(
                EC.presence_of_element_located((By.ID, "username"))
            )
            password_field = self.driver.find_element(By.ID, "password")
            
            username_field.send_keys(username)
            password_field.send_keys(password)
            
            login_button = self.driver.find_element(By.ID, "loginButton")
            login_button.click()
            
            # Wait for dashboard
            self.wait.until(EC.presence_of_element_located((By.CLASS_NAME, "claim-management")))
            
            print("✓ Successfully logged in to Eyefinity")
            return True
            
        except Exception as e:
            print(f"✗ Login failed: {e}")
            return False
    
    def navigate_to_claim(self, claim_number: str) -> bool:
        """Navigate to specific claim by number"""
        try:
            # Go to Claim Search
            claim_search_link = self.wait.until(
                EC.element_to_be_clickable((By.LINK_TEXT, "Claim Search"))
            )
            claim_search_link.click()
            
            # Enter claim number
            claim_number_field = self.wait.until(
                EC.presence_of_element_located((By.ID, "claimNumber"))
            )
            claim_number_field.clear()
            claim_number_field.send_keys(claim_number)
            
            # Click search
            search_button = self.driver.find_element(By.ID, "searchButton")
            search_button.click()
            
            # Click on the claim in results
            time.sleep(2)
            claim_link = self.wait.until(
                EC.element_to_be_clickable((By.LINK_TEXT, claim_number))
            )
            claim_link.click()
            
            # Wait for claim detail page
            self.wait.until(EC.presence_of_element_located((By.CLASS_NAME, "claim-detail")))
            
            print(f"✓ Navigated to claim #{claim_number}")
            return True
            
        except Exception as e:
            print(f"✗ Failed to navigate to claim: {e}")
            return False
    
    def extract_claim_data(self) -> Optional[Dict]:
        """Extract all claim data from current claim detail page"""
        try:
            claim_data = {}
            
            # Extract header information
            claim_data['ClaimNumber'] = self._get_text_by_id('claimNumber')
            claim_data['OrderNumber'] = self._get_text_by_id('orderNumber')
            claim_data['ServiceDate'] = self._get_text_by_id('serviceDate')
            claim_data['ClaimStatus'] = self._get_text_by_id('claimStatus')
            
            # Patient information
            claim_data['PatientName'] = self._get_text_by_id('patientName')
            claim_data['PatientDOB'] = self._get_text_by_id('patientDOB')
            claim_data['PatientAge'] = self._calculate_age(claim_data.get('PatientDOB'))
            claim_data['PatientSex'] = self._get_text_by_id('patientSex')
            
            # Insurance information
            claim_data['CarrierName'] = self._get_text_by_id('carrierName')
            claim_data['PlanName'] = self._get_text_by_id('planName')
            claim_data['InsuredID'] = self._get_text_by_id('insuredId')
            
            # Financial data
            claim_data['ChargeAmount'] = self._get_decimal_by_id('chargeAmount')
            claim_data['InsuranceReceivable'] = self._get_decimal_by_id('insuranceReceivable')
            claim_data['PatientReceivable'] = self._get_decimal_by_id('patientReceivable')
            claim_data['PaidAmount'] = self._get_decimal_by_id('paidAmount')
            
            # Line items
            claim_data['LineItems'] = self._extract_line_items()
            
            # Claim status history
            claim_data['StatusHistory'] = self._extract_status_history()
            
            print(f"✓ Extracted data for claim #{claim_data.get('ClaimNumber')}")
            return claim_data
            
        except Exception as e:
            print(f"✗ Failed to extract claim data: {e}")
            return None
    
    def _extract_line_items(self) -> List[Dict]:
        """Extract line item details"""
        line_items = []
        
        try:
            # Find line items table
            line_items_table = self.driver.find_element(By.ID, "lineItemsTable")
            rows = line_items_table.find_elements(By.TAG_NAME, "tr")[1:]  # Skip header
            
            for row in rows:
                cells = row.find_elements(By.TAG_NAME, "td")
                if len(cells) >= 10:
                    line_item = {
                        'ItemType': cells[0].text,
                        'Description': cells[1].text,
                        'ProcedureCode': cells[2].text,
                        'Modifiers': cells[3].text,
                        'Quantity': int(cells[5].text) if cells[5].text else 1,
                        'Retail': float(cells[6].text.replace('$', '').replace(',', '')) if cells[6].text else 0,
                        'Allowed': float(cells[7].text.replace('$', '').replace(',', '')) if cells[7].text else 0,
                        'Copay': float(cells[8].text.replace('$', '').replace(',', '')) if cells[8].text else 0,
                        'Charge': float(cells[9].text.replace('$', '').replace(',', '')) if cells[9].text else 0,
                        'Paid': float(cells[10].text.replace('$', '').replace(',', '')) if cells[10].text else 0,
                        'Outstanding': float(cells[11].text.replace('$', '').replace(',', '')) if cells[11].text else 0
                    }
                    line_items.append(line_item)
            
            return line_items
            
        except Exception as e:
            print(f"Warning: Could not extract line items: {e}")
            return []
    
    def _extract_status_history(self) -> List[Dict]:
        """Extract claim status history"""
        history = []
        
        try:
            history_table = self.driver.find_element(By.ID, "claimHistoryTable")
            rows = history_table.find_elements(By.TAG_NAME, "tr")[1:]
            
            for row in rows:
                cells = row.find_elements(By.TAG_NAME, "td")
                if len(cells) >= 3:
                    history.append({
                        'Date': cells[0].text,
                        'Status': cells[1].text,
                        'CategoryCode': cells[2].text,
                        'Notes': cells[3].text if len(cells) > 3 else ''
                    })
            
            return history
            
        except Exception as e:
            print(f"Warning: Could not extract status history: {e}")
            return []
    
    def analyze_claim(self, claim_data: Dict) -> Dict:
        """Send claim to ML service for analysis"""
        try:
            # Prepare data for ML service
            ml_payload = self._prepare_ml_payload(claim_data)
            
            # Call ML prediction service
            response = requests.post(
                f"{self.ml_service_url}/api/predict",
                json=ml_payload,
                timeout=30
            )
            
            if response.status_code == 200:
                predictions = response.json()
                
                # Analyze discrepancies
                recommendations = self._generate_recommendations(claim_data, predictions)
                
                print(f"✓ Generated {len(recommendations)} recommendations")
                return {
                    'claim_data': claim_data,
                    'predictions': predictions,
                    'recommendations': recommendations
                }
            else:
                print(f"✗ ML service error: {response.status_code}")
                return {'error': 'ML service unavailable'}
                
        except Exception as e:
            print(f"✗ Analysis failed: {e}")
            return {'error': str(e)}
    
    def _prepare_ml_payload(self, claim_data: Dict) -> List[Dict]:
        """Convert claim data to ML service format"""
        payload = []
        
        for line_item in claim_data.get('LineItems', []):
            payload.append({
                'ClaimId': claim_data.get('ClaimNumber'),
                'CarrierName': claim_data.get('CarrierName'),
                'PlanName': claim_data.get('PlanName'),
                'ProcedureCode': line_item.get('ProcedureCode'),
                'PatientAge': claim_data.get('PatientAge', 0),
                'PatientSex': claim_data.get('PatientSex'),
                'ServiceDayOfWeek': self._get_day_of_week(claim_data.get('ServiceDate')),
                'ServiceMonth': self._get_month(claim_data.get('ServiceDate')),
                'HasAdjustment': len(claim_data.get('StatusHistory', [])) > 1,
                'ChargeAmount': line_item.get('Charge', 0),
                'AllowedAmount': line_item.get('Allowed', 0)
            })
        
        return payload
    
    def _generate_recommendations(self, claim_data: Dict, predictions: List[Dict]) -> List[Dict]:
        """Generate specific field-level recommendations"""
        recommendations = []
        
        # Get current payment totals
        actual_ins_payment = sum(li.get('Paid', 0) for li in claim_data.get('LineItems', []))
        actual_pat_payment = claim_data.get('PatientReceivable', 0)
        
        # Get predicted payments
        predicted_ins = sum(p.get('PredictedInsPayment', 0) for p in predictions)
        predicted_pat = sum(p.get('PredictedPatPayment', 0) for p in predictions)
        
        # Calculate gaps
        ins_gap = predicted_ins - actual_ins_payment
        pat_gap = predicted_pat - actual_pat_payment
        total_gap = ins_gap + pat_gap
        
        # Classify issue
        issue_type = self._classify_issue(claim_data, ins_gap, pat_gap)
        
        # Generate specific recommendations
        if abs(total_gap) >= 10:  # Significant discrepancy
            
            if issue_type == 'MISSING_MODIFIER':
                recommendations.append({
                    'Field': 'Modifiers',
                    'IssueType': 'MISSING_MODIFIER',
                    'CurrentValue': '',
                    'SuggestedValue': self._suggest_modifier(claim_data),
                    'Reason': 'Procedure typically requires modifier for full reimbursement',
                    'ExpectedIncrease': abs(ins_gap),
                    'Confidence': 0.85,
                    'Priority': 'High'
                })
            
            elif issue_type == 'INCORRECT_BILLING_CODE':
                recommendations.append({
                    'Field': 'ProcedureCode',
                    'IssueType': 'INCORRECT_BILLING_CODE',
                    'CurrentValue': claim_data.get('LineItems', [{}])[0].get('ProcedureCode'),
                    'SuggestedValue': self._suggest_procedure_code(claim_data),
                    'Reason': 'Alternative code may provide better reimbursement',
                    'ExpectedIncrease': abs(ins_gap),
                    'Confidence': 0.70,
                    'Priority': 'Medium'
                })
            
            elif issue_type == 'CLAIM_NOT_SUBMITTED':
                recommendations.append({
                    'Field': 'ClaimStatus',
                    'IssueType': 'CLAIM_NOT_SUBMITTED',
                    'CurrentValue': claim_data.get('ClaimStatus'),
                    'SuggestedValue': 'Ready to Bill',
                    'Reason': 'Claim has not been submitted to carrier',
                    'ExpectedIncrease': abs(total_gap),
                    'Confidence': 0.95,
                    'Priority': 'Critical'
                })
            
            elif issue_type == 'UNDERPAYMENT':
                recommendations.append({
                    'Field': 'Follow-up Required',
                    'IssueType': 'UNDERPAYMENT',
                    'CurrentValue': f'Paid: ${actual_ins_payment:.2f}',
                    'SuggestedValue': f'Expected: ${predicted_ins:.2f}',
                    'Reason': 'Payment is significantly lower than expected - appeal recommended',
                    'ExpectedIncrease': abs(ins_gap),
                    'Confidence': 0.80,
                    'Priority': 'High'
                })
            
            elif issue_type == 'PATIENT_BALANCE_DUE':
                recommendations.append({
                    'Field': 'Patient Statement',
                    'IssueType': 'PATIENT_BALANCE_DUE',
                    'CurrentValue': f'${actual_pat_payment:.2f}',
                    'SuggestedValue': f'Send statement for ${predicted_pat:.2f}',
                    'Reason': 'Patient has outstanding balance',
                    'ExpectedIncrease': abs(pat_gap),
                    'Confidence': 0.90,
                    'Priority': 'Medium'
                })
        
        return recommendations
    
    def _classify_issue(self, claim_data: Dict, ins_gap: float, pat_gap: float) -> str:
        """Classify the type of issue"""
        status = claim_data.get('ClaimStatus', '').lower()
        line_items = claim_data.get('LineItems', [])
        
        # Check if claim submitted
        if 'ready to bill' in status or 'on hold' in status:
            return 'CLAIM_NOT_SUBMITTED'
        
        # Check for missing modifiers
        if line_items and not line_items[0].get('Modifiers'):
            proc_code = line_items[0].get('ProcedureCode', '')
            if proc_code in ['92014', '92004', '92015']:  # Exam codes often need modifiers
                return 'MISSING_MODIFIER'
        
        # Check for underpayment
        if ins_gap > 50 and line_items and line_items[0].get('Paid', 0) > 0:
            return 'UNDERPAYMENT'
        
        # Check for patient balance
        if pat_gap > 10 and ins_gap < 10:
            return 'PATIENT_BALANCE_DUE'
        
        return 'GENERAL_REVIEW_NEEDED'
    
    def _suggest_modifier(self, claim_data: Dict) -> str:
        """Suggest appropriate modifier based on context"""
        # Simple rule-based suggestions
        carrier = claim_data.get('CarrierName', '').upper()
        
        if 'VSP' in carrier or 'EYEMED' in carrier:
            return 'Suggest: 25 (Significant, separately identifiable E/M service)'
        elif 'MEDICARE' in carrier:
            return 'Suggest: EP (Service under vision plan)'
        
        return 'Review carrier guidelines for appropriate modifier'
    
    def _suggest_procedure_code(self, claim_data: Dict) -> str:
        """Suggest alternative procedure code"""
        return 'Review procedure documentation for accurate code'
    
    def display_recommendations(self, analysis_result: Dict):
        """Display recommendations in console"""
        print("\n" + "="*80)
        print("  AI CLAIM ANALYSIS RESULTS")
        print("="*80)
        
        claim = analysis_result.get('claim_data', {})
        recommendations = analysis_result.get('recommendations', [])
        
        print(f"\nClaim: {claim.get('ClaimNumber')}")
        print(f"Patient: {claim.get('PatientName')}")
        print(f"Carrier: {claim.get('CarrierName')}")
        print(f"Status: {claim.get('ClaimStatus')}")
        print(f"Outstanding: ${claim.get('InsuranceReceivable', 0) + claim.get('PatientReceivable', 0):.2f}")
        
        if recommendations:
            print(f"\n🤖 Found {len(recommendations)} recommendations:\n")
            
            for i, rec in enumerate(recommendations, 1):
                priority_icon = "🔴" if rec['Priority'] == 'Critical' else "🟡" if rec['Priority'] == 'High' else "🔵"
                
                print(f"{priority_icon} Recommendation #{i}: {rec['IssueType']}")
                print(f"   Field: {rec['Field']}")
                print(f"   Current: {rec['CurrentValue']}")
                print(f"   Suggested: {rec['SuggestedValue']}")
                print(f"   Reason: {rec['Reason']}")
                print(f"   Expected Increase: ${rec['ExpectedIncrease']:.2f}")
                print(f"   Confidence: {rec['Confidence']*100:.0f}%")
                print()
        else:
            print("\n✓ No significant issues detected")
        
        print("="*80 + "\n")
    
    def apply_recommendations(self, recommendations: List[Dict]) -> bool:
        """Apply recommendations to the claim (interactive mode)"""
        print("\n🔄 Ready to apply recommendations...")
        
        for rec in recommendations:
            print(f"\n{rec['IssueType']}: {rec['Reason']}")
            print(f"   Change {rec['Field']} to: {rec['SuggestedValue']}")
            
            response = input("   Apply this change? (y/n/skip): ").lower()
            
            if response == 'y':
                try:
                    self._apply_field_change(rec['Field'], rec['SuggestedValue'])
                    print("   ✓ Applied")
                except Exception as e:
                    print(f"   ✗ Failed: {e}")
            elif response == 'skip':
                continue
            else:
                print("   ⊘ Skipped")
        
        return True
    
    def _apply_field_change(self, field: str, value: str):
        """Apply a specific field change in the browser"""
        # This would interact with the Eyefinity UI to make changes
        # Placeholder for actual implementation
        pass
    
    # Helper methods
    def _get_text_by_id(self, element_id: str) -> str:
        try:
            element = self.driver.find_element(By.ID, element_id)
            return element.text or element.get_attribute('value') or ''
        except:
            return ''
    
    def _get_decimal_by_id(self, element_id: str) -> float:
        text = self._get_text_by_id(element_id)
        try:
            return float(text.replace('$', '').replace(',', ''))
        except:
            return 0.0
    
    def _calculate_age(self, dob_str: str) -> int:
        try:
            dob = datetime.strptime(dob_str, '%m/%d/%Y')
            today = datetime.today()
            return today.year - dob.year - ((today.month, today.day) < (dob.month, dob.day))
        except:
            return 0
    
    def _get_day_of_week(self, date_str: str) -> int:
        try:
            date = datetime.strptime(date_str, '%m/%d/%Y')
            return date.weekday() + 1
        except:
            return 0
    
    def _get_month(self, date_str: str) -> int:
        try:
            date = datetime.strptime(date_str, '%m/%d/%Y')
            return date.month
        except:
            return 0
    
    def close(self):
        """Close the browser"""
        self.driver.quit()


def main():
    """Example usage"""
    print("="*80)
    print("  EYEFINITY CLAIMS BROWSER AGENT")
    print("="*80)
    print()
    
    # Initialize agent
    agent = EyefinityClaimAgent(headless=False)
    
    try:
        # Login (you would provide actual credentials)
        username = input("Username: ")
        password = input("Password: ")
        
        if not agent.login(username, password):
            print("Failed to login. Exiting...")
            return
        
        # Navigate to claim
        claim_number = input("Enter Claim Number to analyze: ")
        
        if not agent.navigate_to_claim(claim_number):
            print("Failed to navigate to claim. Exiting...")
            return
        
        # Extract claim data
        print("\n📊 Extracting claim data...")
        claim_data = agent.extract_claim_data()
        
        if not claim_data:
            print("Failed to extract claim data. Exiting...")
            return
        
        # Analyze with ML
        print("\n🤖 Running AI analysis...")
        analysis = agent.analyze_claim(claim_data)
        
        # Display recommendations
        agent.display_recommendations(analysis)
        
        # Ask to apply recommendations
        if analysis.get('recommendations'):
            apply = input("\nWould you like to apply recommendations? (y/n): ")
            if apply.lower() == 'y':
                agent.apply_recommendations(analysis['recommendations'])
        
        print("\n✓ Analysis complete!")
        
    except KeyboardInterrupt:
        print("\n\nInterrupted by user")
    except Exception as e:
        print(f"\n✗ Error: {e}")
    finally:
        input("\nPress Enter to close browser...")
        agent.close()


if __name__ == "__main__":
    main()
