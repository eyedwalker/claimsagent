using ClaimsMLFramework.Application.Engines;
using ClaimsMLFramework.Application.Managers;
using ClaimsMLFramework.Domain;
using ClaimsMLFramework.Infrastructure.Accessors;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

Console.WriteLine(new string('=', 70));
Console.WriteLine("  CLAIMS PROJECTOR - ML-Powered Claim Projection Engine");
Console.WriteLine(new string('=', 70));
Console.WriteLine();

// Setup configuration
var config = new ConfigurationBuilder()
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

var connectionString = config.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string not found");

// Setup logging
using var loggerFactory = LoggerFactory.Create(builder =>
{
    builder
        .AddConsole()
        .SetMinimumLevel(LogLevel.Information);
});

// Create services
var accessor = new ClaimProjectionAccessor(
    connectionString,
    loggerFactory.CreateLogger<ClaimProjectionAccessor>());

var engine = new ClaimProjectionEngine(
    accessor,
    loggerFactory.CreateLogger<ClaimProjectionEngine>(),
    mlServiceUrl: "http://localhost:5000");

var manager = new ClaimProjectionManager(
    engine,
    loggerFactory.CreateLogger<ClaimProjectionManager>());

Console.WriteLine("✓ Services initialized");
Console.WriteLine("✓ Connected to ML service: http://localhost:5000");
Console.WriteLine();

// Interactive menu
while (true)
{
    Console.WriteLine(new string('=', 70));
    Console.WriteLine("SELECT AN OPTION:");
    Console.WriteLine(new string('=', 70));
    Console.WriteLine();
    Console.WriteLine("  1 - Build VSP Comprehensive Exam Claim");
    Console.WriteLine("  2 - Build EyeMed Routine Exam + Lenses Claim");
    Console.WriteLine("  3 - Build Custom Claim (Interactive)");
    Console.WriteLine("  4 - Compare Multiple Carriers");
    Console.WriteLine("  5 - Project & Compare with Actual Claim");
    Console.WriteLine("  6 - Exit");
    Console.WriteLine();
    Console.Write("Enter choice (1-6): ");

    var choice = Console.ReadLine();
    Console.WriteLine();

    try
    {
        switch (choice)
        {
            case "1":
                await BuildVSPComprehensiveExam(manager);
                break;
            case "2":
                await BuildEyeMedRoutineExam(manager);
                break;
            case "3":
                await BuildCustomClaim(manager);
                break;
            case "4":
                await CompareCarriers(manager);
                break;
            case "5":
                await ProjectAndCompare(manager);
                break;
            case "6":
                Console.WriteLine("Goodbye!");
                return;
            default:
                Console.WriteLine("Invalid choice. Please try again.");
                break;
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"❌ ERROR: {ex.Message}");
    }

    Console.WriteLine();
    Console.WriteLine("Press any key to continue...");
    Console.ReadKey();
    Console.Clear();
}

// Example scenarios
async Task BuildVSPComprehensiveExam(ClaimProjectionManager manager)
{
    Console.WriteLine(new string('=', 70));
    Console.WriteLine("  SCENARIO: VSP Comprehensive Exam");
    Console.WriteLine(new string('=', 70));
    Console.WriteLine();

    var request = new ClaimProjectionRequest
    {
        CarrierName = "VSP",
        PlanName = "VSP CHOICE",
        ServiceDate = DateTime.Today,
        PatientAge = 45,
        PatientSex = "F",
        LineItems = new List<LineItemRequest>
        {
            new() { ProcedureCode = "92014", ChargeAmount = 250.00m, Quantity = 1 }, // Comprehensive exam
            new() { ProcedureCode = "92015", ChargeAmount = 150.00m, Quantity = 1 }  // Refraction
        }
    };

    await ProjectAndDisplay(manager, request);
}

async Task BuildEyeMedRoutineExam(ClaimProjectionManager manager)
{
    Console.WriteLine(new string('=', 70));
    Console.WriteLine("  SCENARIO: EyeMed Routine Exam + Lenses");
    Console.WriteLine(new string('=', 70));
    Console.WriteLine();

    var request = new ClaimProjectionRequest
    {
        CarrierName = "EYEMED",
        PlanName = "EYEMED",
        ServiceDate = DateTime.Today,
        PatientAge = 32,
        PatientSex = "M",
        LineItems = new List<LineItemRequest>
        {
            new() { ProcedureCode = "92004", ChargeAmount = 200.00m, Quantity = 1 }, // Routine exam
            new() { ProcedureCode = "V2100", ChargeAmount = 150.00m, Quantity = 1 }, // Single vision lenses
            new() { ProcedureCode = "V2020", ChargeAmount = 80.00m, Quantity = 1 }   // Frame
        }
    };

    await ProjectAndDisplay(manager, request);
}

async Task BuildCustomClaim(ClaimProjectionManager manager)
{
    Console.WriteLine(new string('=', 70));
    Console.WriteLine("  BUILD CUSTOM CLAIM");
    Console.WriteLine(new string('=', 70));
    Console.WriteLine();

    Console.Write("Carrier Name (e.g., VSP, EYEMED): ");
    var carrier = Console.ReadLine() ?? "VSP";

    Console.Write("Plan Name (e.g., VSP CHOICE): ");
    var plan = Console.ReadLine() ?? "VSP CHOICE";

    Console.Write("Patient Age: ");
    var age = int.TryParse(Console.ReadLine(), out var parsedAge) ? parsedAge : 40;

    Console.Write("Patient Sex (M/F/U): ");
    var sex = Console.ReadLine()?.ToUpper() ?? "U";

    var lineItems = new List<LineItemRequest>();
    while (true)
    {
        Console.WriteLine();
        Console.Write("Procedure Code (or press Enter to finish): ");
        var procCode = Console.ReadLine();
        if (string.IsNullOrEmpty(procCode)) break;

        Console.Write("Charge Amount: $");
        var charge = decimal.TryParse(Console.ReadLine(), out var parsedCharge) ? parsedCharge : 100m;

        lineItems.Add(new LineItemRequest
        {
            ProcedureCode = procCode,
            ChargeAmount = charge,
            Quantity = 1
        });

        Console.WriteLine($"  ✓ Added {procCode} - ${charge:N2}");
    }

    if (!lineItems.Any())
    {
        Console.WriteLine("No line items added. Cancelling.");
        return;
    }

    var request = new ClaimProjectionRequest
    {
        CarrierName = carrier,
        PlanName = plan,
        ServiceDate = DateTime.Today,
        PatientAge = age,
        PatientSex = sex,
        LineItems = lineItems
    };

    await ProjectAndDisplay(manager, request);
}

async Task CompareCarriers(ClaimProjectionManager manager)
{
    Console.WriteLine(new string('=', 70));
    Console.WriteLine("  CARRIER COMPARISON: Comprehensive Exam");
    Console.WriteLine(new string('=', 70));
    Console.WriteLine();

    var scenarios = new List<ClaimProjectionRequest>
    {
        new()
        {
            CarrierName = "VSP",
            PlanName = "VSP CHOICE",
            ServiceDate = DateTime.Today,
            PatientAge = 45,
            PatientSex = "F",
            LineItems = new List<LineItemRequest>
            {
                new() { ProcedureCode = "92014", ChargeAmount = 250.00m }
            }
        },
        new()
        {
            CarrierName = "EYEMED",
            PlanName = "EYEMED",
            ServiceDate = DateTime.Today,
            PatientAge = 45,
            PatientSex = "F",
            LineItems = new List<LineItemRequest>
            {
                new() { ProcedureCode = "92014", ChargeAmount = 250.00m }
            }
        },
        new()
        {
            CarrierName = "DAVIS VISION",
            PlanName = "DAVIS VISION",
            ServiceDate = DateTime.Today,
            PatientAge = 45,
            PatientSex = "F",
            LineItems = new List<LineItemRequest>
            {
                new() { ProcedureCode = "92014", ChargeAmount = 250.00m }
            }
        }
    };

    var result = await manager.CompareScenarios(scenarios);

    if (!result.IsSuccess)
    {
        Console.WriteLine($"❌ ERROR: {result.ErrorMessage}");
        return;
    }

    Console.WriteLine($"{"Carrier",-20} {"Ins Payment",12} {"Pat Payment",12} {"Total",12} {"Rate",8} {"Risk",10}");
    Console.WriteLine(new string('-', 80));

    foreach (var analysis in result.Data!)
    {
        Console.WriteLine(
            $"{analysis.Projection!.CarrierName,-20} " +
            $"${analysis.ExpectedInsPayment,11:N2} " +
            $"${analysis.ExpectedPatPayment,11:N2} " +
            $"${analysis.ExpectedInsPayment + analysis.ExpectedPatPayment,11:N2} " +
            $"{analysis.PaymentRate,7:F1}% " +
            $"{analysis.OverallRisk,10}");
    }

    Console.WriteLine();
    Console.WriteLine("Best Option: " + result.Data!.OrderByDescending(a => a.PaymentRate).First().Projection!.CarrierName);
}

async Task ProjectAndDisplay(ClaimProjectionManager manager, ClaimProjectionRequest request)
{
    Console.WriteLine($"Carrier: {request.CarrierName} / {request.PlanName}");
    Console.WriteLine($"Service Date: {request.ServiceDate:yyyy-MM-dd}");
    Console.WriteLine($"Patient: Age {request.PatientAge}, Sex {request.PatientSex}");
    Console.WriteLine();
    Console.WriteLine("Projecting claim...");

    var result = await manager.BuildAndAnalyzeClaimAsync(request);

    if (!result.IsSuccess)
    {
        Console.WriteLine($"❌ ERROR: {result.ErrorMessage}");
        return;
    }

    var analysis = result.Data!;
    var projection = analysis.Projection!;

    Console.WriteLine();
    Console.WriteLine(new string('=', 70));
    Console.WriteLine("  PROJECTION RESULTS");
    Console.WriteLine(new string('=', 70));
    Console.WriteLine();

    // Line items
    Console.WriteLine("LINE ITEMS:");
    Console.WriteLine(new string('-', 70));
    Console.WriteLine($"{"Code",-10} {"Charge",10} {"Ins Pmt",10} {"Pat Pmt",10} {"Rate",8} {"Risk",10}");
    Console.WriteLine(new string('-', 70));

    foreach (var item in projection.LineItems)
    {
        Console.WriteLine(
            $"{item.ProcedureCode,-10} " +
            $"${item.ChargeAmount,9:N2} " +
            $"${item.PredictedInsPayment,9:N2} " +
            $"${item.PredictedPatPayment,9:N2} " +
            $"{item.PredictedPaymentRate,7:F1}% " +
            $"{item.RiskLevel,10}");
    }

    Console.WriteLine();

    // Totals
    Console.WriteLine("FINANCIAL SUMMARY:");
    Console.WriteLine(new string('-', 70));
    Console.WriteLine($"  Total Charges:             ${analysis.TotalCharges,12:N2}");
    Console.WriteLine($"  Expected Insurance:        ${analysis.ExpectedInsPayment,12:N2}");
    Console.WriteLine($"  Expected Patient:          ${analysis.ExpectedPatPayment,12:N2}");
    Console.WriteLine($"  Expected Total Payment:    ${analysis.ExpectedInsPayment + analysis.ExpectedPatPayment,12:N2}");
    Console.WriteLine($"  Expected Adjustments:      ${analysis.ExpectedAdjustments,12:N2}");
    Console.WriteLine($"  Expected AR:               ${analysis.ExpectedAR,12:N2}");
    Console.WriteLine($"  Payment Rate:              {analysis.PaymentRate,12:F1}%");
    Console.WriteLine($"  Avg Confidence:            {analysis.AvgConfidence,12:P0}");
    Console.WriteLine();

    // Risk profile
    Console.WriteLine("RISK PROFILE:");
    Console.WriteLine(new string('-', 70));
    Console.WriteLine($"  Overall Risk: {analysis.OverallRisk}");
    Console.WriteLine($"  Risk Distribution: {analysis.RiskProfile}");
    Console.WriteLine();

    // Insights
    if (analysis.Insights.Any())
    {
        Console.WriteLine("INSIGHTS:");
        Console.WriteLine(new string('-', 70));
        foreach (var insight in analysis.Insights)
        {
            Console.WriteLine($"  {insight}");
        }
        Console.WriteLine();
    }

    // Action items
    if (analysis.ActionItems.Any())
    {
        Console.WriteLine("ACTION ITEMS:");
        Console.WriteLine(new string('-', 70));
        for (int i = 0; i < analysis.ActionItems.Count; i++)
        {
            Console.WriteLine($"  {i + 1}. {analysis.ActionItems[i]}");
        }
        Console.WriteLine();
    }

    // Line item recommendations
    var itemsWithRecs = projection.LineItems.Where(li => li.Recommendations.Any()).ToList();
    if (itemsWithRecs.Any())
    {
        Console.WriteLine("LINE ITEM RECOMMENDATIONS:");
        Console.WriteLine(new string('-', 70));
        foreach (var item in itemsWithRecs)
        {
            Console.WriteLine($"  {item.ProcedureCode}:");
            foreach (var rec in item.Recommendations)
            {
                Console.WriteLine($"    • {rec}");
            }
        }
        Console.WriteLine();
    }
}

async Task ProjectAndCompare(ClaimProjectionManager manager)
{
    Console.WriteLine(new string('=', 70));
    Console.WriteLine("  PROJECTION vs ACTUAL COMPARISON");
    Console.WriteLine(new string('=', 70));
    Console.WriteLine();

    var request = new ClaimProjectionRequest
    {
        CarrierName = "VSP",
        PlanName = "VSP CHOICE",
        ServiceDate = DateTime.Today.AddDays(-30), // Look for recent claims
        PatientAge = 45,
        PatientSex = "F",
        LineItems = new List<LineItemRequest>
        {
            new() { ProcedureCode = "92014", ChargeAmount = 250.00m, Quantity = 1 }
        }
    };

    Console.WriteLine($"Building projection and finding matching claims...");
    Console.WriteLine($"Carrier: {request.CarrierName} / {request.PlanName}");
    Console.WriteLine($"Procedures: {string.Join(", ", request.LineItems.Select(li => li.ProcedureCode))}");
    Console.WriteLine();

    var result = await manager.ProjectAndCompareAsync(request);

    if (!result.IsSuccess)
    {
        Console.WriteLine($"❌ ERROR: {result.ErrorMessage}");
        return;
    }

    var comparison = result.Data!;

    if (comparison.MatchingClaim == null)
    {
        Console.WriteLine("⚠️  No matching historical claims found");
        Console.WriteLine();
        Console.WriteLine("Showing projection only:");
        await ProjectAndDisplay(manager, request);
        return;
    }

    Console.WriteLine(new string('=', 70));
    Console.WriteLine("  COMPARISON RESULTS");
    Console.WriteLine(new string('=', 70));
    Console.WriteLine();

    // Matching claim info
    Console.WriteLine("MATCHED HISTORICAL CLAIM:");
    Console.WriteLine(new string('-', 70));
    Console.WriteLine($"  Claim ID: {comparison.MatchingClaim.ClaimId}");
    Console.WriteLine($"  Service Date: {comparison.MatchingClaim.ServiceDate:yyyy-MM-dd}");
    Console.WriteLine($"  Patient: Age {comparison.MatchingClaim.PatientAge}, Sex {comparison.MatchingClaim.PatientSex}");
    Console.WriteLine($"  Line Items: {comparison.MatchingClaim.LineItemCount}");
    Console.WriteLine();

    // Comparison table
    if (comparison.ComparisonMetrics != null)
    {
        var metrics = comparison.ComparisonMetrics;

        Console.WriteLine("PREDICTED vs ACTUAL:");
        Console.WriteLine(new string('-', 70));
        Console.WriteLine($"{"Metric",-30} {"Predicted",15} {"Actual",15} {"Variance",15}");
        Console.WriteLine(new string('-', 70));
        Console.WriteLine(
            $"{"Insurance Payment:",-30} " +
            $"${comparison.ProjectionAnalysis!.ExpectedInsPayment,14:N2} " +
            $"${comparison.MatchingClaim.TotalInsPayment,14:N2} " +
            $"${metrics.InsPaymentVariance,14:N2}");
        Console.WriteLine(
            $"{"Patient Payment:",-30} " +
            $"${comparison.ProjectionAnalysis.ExpectedPatPayment,14:N2} " +
            $"${comparison.MatchingClaim.TotalPatPayment,14:N2} " +
            $"${metrics.PatPaymentVariance,14:N2}");
        Console.WriteLine(new string('-', 70));
        Console.WriteLine(
            $"{"TOTAL PAYMENT:",-30} " +
            $"${metrics.PredictedTotal,14:N2} " +
            $"${metrics.ActualTotal,14:N2} " +
            $"${metrics.Variance,14:N2}");
        Console.WriteLine();

        // Accuracy metrics
        Console.WriteLine("ACCURACY METRICS:");
        Console.WriteLine(new string('-', 70));
        Console.WriteLine($"  Overall Accuracy:        {metrics.OverallAccuracy,12:P1}  ({metrics.AccuracyGrade})");
        Console.WriteLine($"  Insurance Accuracy:      {metrics.InsPaymentAccuracy,12:P1}");
        Console.WriteLine($"  Patient Accuracy:        {metrics.PatPaymentAccuracy,12:P1}");
        Console.WriteLine($"  Absolute Error:          ${metrics.AbsoluteError,12:N2}");
        Console.WriteLine($"  Percentage Error:        {metrics.PercentageError,12:F1}%");
        Console.WriteLine();

        // Line item details
        if (metrics.LineItemComparisons.Any())
        {
            Console.WriteLine("LINE ITEM COMPARISON:");
            Console.WriteLine(new string('-', 70));
            Console.WriteLine($"{"Code",-10} {"Pred Ins",10} {"Act Ins",10} {"Pred Pat",10} {"Act Pat",10} {"Accuracy",10}");
            Console.WriteLine(new string('-', 70));
            foreach (var item in metrics.LineItemComparisons)
            {
                Console.WriteLine(
                    $"{item.ProcedureCode,-10} " +
                    $"${item.PredictedInsPayment,9:N2} " +
                    $"${item.ActualInsPayment,9:N2} " +
                    $"${item.PredictedPatPayment,9:N2} " +
                    $"${item.ActualPatPayment,9:N2} " +
                    $"{item.Accuracy,9:P0}");
            }
            Console.WriteLine();
        }

        // Interpretation
        Console.WriteLine("INTERPRETATION:");
        Console.WriteLine(new string('-', 70));
        if (metrics.OverallAccuracy >= 0.85m)
        {
            Console.WriteLine("  ✅ Excellent prediction accuracy! Model is performing very well.");
        }
        else if (metrics.OverallAccuracy >= 0.75m)
        {
            Console.WriteLine("  ✓ Good prediction accuracy. Minor variance within acceptable range.");
        }
        else if (metrics.OverallAccuracy >= 0.60m)
        {
            Console.WriteLine("  ⚠️  Fair prediction accuracy. Consider reviewing model or data.");
        }
        else
        {
            Console.WriteLine("  ❌ Poor prediction accuracy. Model may need retraining.");
        }

        if (Math.Abs(metrics.VariancePct) > 20)
        {
            Console.WriteLine($"  ⚠️  High variance ({metrics.VariancePct:+0.0;-0.0}%) - investigate pricing or plan changes.");
        }

        Console.WriteLine();
    }
}
