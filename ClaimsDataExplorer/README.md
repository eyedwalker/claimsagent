# Claims Data Explorer

## Purpose
Console application to explore and analyze data in the `blink_copy` database.

## Queries Executed

### 1. Database Statistics
- Row counts for major tables
- Date ranges for claims and transactions

### 2. Recent Claims Sample
- 10 most recent claims with patient, carrier, and AR details
- Shows data structure and current values

### 3. AR by Carrier
- Top 10 carriers by outstanding AR
- Insurance AR vs Patient AR breakdown
- Fully paid claim count

### 4. Data Quality Checks
- Missing transaction numbers
- Missing procedure codes
- Claims without line items
- Zero AR line items

### 5. Payment Timing Analysis
- Average days from service to payment
- Payment timeline distribution (30/60/90 days)
- Min/max/median payment times

### 6. Line Item Status Distribution
- Breakdown of workflow states
- Percentage distribution

### 7. Top Procedure Codes
- 15 most common CPT codes (last 6 months)
- Usage frequency and average charges
- Outstanding AR per code

### 8. Carrier Performance
- Payment speed by carrier
- 30-day payment rate
- Top 10 carriers by volume

## Usage

```bash
cd ClaimsDataExplorer
dotnet run
```

## Output
All results print to console with formatted tables.

## Connection
Uses `blink_copy` database via connection string in `appsettings.json`.
