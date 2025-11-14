using Microsoft.Extensions.Logging;
using ClaimsMLFramework.Application.Engines;
using ClaimsMLFramework.Application.Managers;
using ClaimsMLFramework.Infrastructure.Accessors;

namespace ClaimsMLFramework.Examples;

/// <summary>
/// Example: Training ML models and making predictions
/// </summary>
public static class MLTrainingExample
{
    public static async Task RunAsync(string connectionString, ILogger logger)
    {
        Console.WriteLine("=== ML MODEL TRAINING EXAMPLE ===\n");

        // Setup infrastructure
        var loggerFactory = LoggerFactory.Create(b => b.AddConsole());
        
        var claimAccessor = new ClaimInfoAccessor(
            connectionString, 
            loggerFactory.CreateLogger<ClaimInfoAccessor>());
        
        var serviceAccessor = new ClaimServiceAccessor(
            connectionString,
            loggerFactory.CreateLogger<ClaimServiceAccessor>());

        var analysisEngine = new ClaimAnalysisEngine(
            claimAccessor,
            serviceAccessor,
            loggerFactory.CreateLogger<ClaimAnalysisEngine>());

        var predictionEngine = new ClaimPredictionEngine(
            claimAccessor,
            serviceAccessor,
            loggerFactory.CreateLogger<ClaimPredictionEngine>());

        var manager = new ClaimMLManager(
            analysisEngine,
            predictionEngine,
            loggerFactory.CreateLogger<ClaimMLManager>());

        // Train models using last 90 days of data
        var endDate = DateTime.Today;
        var startDate = endDate.AddDays(-90);

        Console.WriteLine($"Training ML models with data from {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}");
        Console.WriteLine("This may take a few minutes...\n");

        var modelSuiteResult = await manager.BuildMLModelSuiteAsync(startDate, endDate, 50000);

        if (!modelSuiteResult.IsSuccess || modelSuiteResult.Data == null)
        {
            Console.WriteLine($"Error building models: {modelSuiteResult.ErrorMessage}");
            return;
        }

        var modelSuite = modelSuiteResult.Data;

        Console.WriteLine("✓ Models trained successfully!\n");
        Console.WriteLine("PAYMENT PREDICTION MODEL:");
        Console.WriteLine($"  Training Records: {modelSuite.PaymentPredictionModel.TrainingRecords:N0}");
        Console.WriteLine($"  R² Score: {modelSuite.PaymentPredictionModel.RSquared:F4}");
        Console.WriteLine($"  Mean Absolute Error: ${modelSuite.PaymentPredictionModel.MeanAbsoluteError:N2}");
        Console.WriteLine($"  RMSE: ${modelSuite.PaymentPredictionModel.RootMeanSquaredError:N2}\n");

        Console.WriteLine("DENIAL RISK MODEL:");
        Console.WriteLine($"  Training Records: {modelSuite.DenialRiskModel.TrainingRecords:N0}");
        Console.WriteLine($"  Accuracy: {modelSuite.DenialRiskModel.Accuracy:F4}");
        Console.WriteLine($"  AUC-ROC: {modelSuite.DenialRiskModel.AreaUnderRocCurve:F4}\n");

        // Make sample predictions
        Console.WriteLine("=== SAMPLE PREDICTIONS ===\n");

        var testCases = new[]
        {
            new { Charge = 250f, PatientResp = 25f, Provider = "PROV001", Status = "APPROVED", Description = "Standard eye exam" },
            new { Charge = 1500f, PatientResp = 150f, Provider = "PROV001", Status = "APPROVED", Description = "Comprehensive vision care" },
            new { Charge = 85f, PatientResp = 0f, Provider = "PROV002", Status = "PENDING", Description = "Routine check-up" }
        };

        Console.WriteLine($"{"Description",-30} {"Charge",-12} {"Predicted",-12} {"Reimb %",-12} {"Confidence",-12}");
        Console.WriteLine(new string('-', 78));

        foreach (var test in testCases)
        {
            var prediction = predictionEngine.PredictPayment(
                modelSuite.PaymentPredictionModel,
                test.Charge,
                test.PatientResp,
                test.Provider,
                test.Status);

            if (prediction.IsSuccess && prediction.Data != null)
            {
                var p = prediction.Data;
                Console.WriteLine($"{test.Description,-30} ${test.Charge,-11:N2} ${p.PredictedPayment,-11:N2} {p.ExpectedReimbursementRate,-11:F2}% {p.Confidence,-11:F2}%");
            }
        }

        Console.WriteLine("\n=== TRAINING COMPLETE ===\n");
    }
}
