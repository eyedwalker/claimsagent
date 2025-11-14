using Microsoft.Extensions.Logging;
using Microsoft.ML;
using Microsoft.ML.Data;
using ClaimsMLFramework.Infrastructure.Accessors;
using ClaimsMLFramework.Domain.Results;

namespace ClaimsMLFramework.Application.Engines;

/// <summary>
/// ML Engine for claim predictions using ML.NET
/// Provides payment prediction, denial risk assessment, and cost forecasting
/// </summary>
public class ClaimPredictionEngine
{
    private readonly ClaimInfoAccessor _claimAccessor;
    private readonly ClaimServiceAccessor _serviceAccessor;
    private readonly ILogger<ClaimPredictionEngine> _logger;
    private readonly MLContext _mlContext;

    public ClaimPredictionEngine(
        ClaimInfoAccessor claimAccessor,
        ClaimServiceAccessor serviceAccessor,
        ILogger<ClaimPredictionEngine> logger)
    {
        _claimAccessor = claimAccessor;
        _serviceAccessor = serviceAccessor;
        _logger = logger;
        _mlContext = new MLContext(seed: 42);
    }

    /// <summary>
    /// Trains a payment amount prediction model
    /// </summary>
    public async Task<Result<PaymentPredictionModel>> TrainPaymentPredictionModelAsync(
        DateTime startDate,
        DateTime endDate,
        int maxRows = 50000)
    {
        _logger.LogInformation("Training payment prediction model with data from {StartDate} to {EndDate}", 
            startDate, endDate);

        try
        {
            // Load training data
            var claimsResult = await _claimAccessor.GetByDateRangeAsync(
                startDate, endDate, 1, maxRows);
            
            if (!claimsResult.IsSuccess || claimsResult.Data == null)
            {
                return Result<PaymentPredictionModel>.Failure(
                    "Failed to load training data");
            }

            var claims = claimsResult.Data
                .Where(c => c.ClaimChargeAmt.HasValue && 
                           c.ClaimPaymentAmt.HasValue &&
                           c.ClaimChargeAmt > 0)
                .Select(c => new ClaimTrainingData
                {
                    ChargeAmount = (float)c.ClaimChargeAmt!.Value,
                    PaymentAmount = (float)c.ClaimPaymentAmt!.Value,
                    PatientResponsibility = (float)(c.PatientResponsibilityAmt ?? 0),
                    ProviderId = c.ProviderID,
                    StatusCode = c.ClaimStatusCd ?? "UNKNOWN"
                })
                .ToList();

            if (claims.Count < 100)
            {
                return Result<PaymentPredictionModel>.Failure(
                    $"Insufficient training data: {claims.Count} records (minimum 100 required)");
            }

            _logger.LogInformation("Training with {Count} records", claims.Count);

            // Create data view
            var dataView = _mlContext.Data.LoadFromEnumerable(claims);

            // Split into train/test sets (80/20)
            var split = _mlContext.Data.TrainTestSplit(dataView, testFraction: 0.2);

            // Define training pipeline
            var pipeline = _mlContext.Transforms.Categorical.OneHotEncoding("ProviderIdEncoded", "ProviderId")
                .Append(_mlContext.Transforms.Categorical.OneHotEncoding("StatusCodeEncoded", "StatusCode"))
                .Append(_mlContext.Transforms.Concatenate("Features",
                    "ChargeAmount",
                    "PatientResponsibility",
                    "ProviderIdEncoded",
                    "StatusCodeEncoded"))
                .Append(_mlContext.Regression.Trainers.FastTree(
                    labelColumnName: "PaymentAmount",
                    numberOfLeaves: 20,
                    minimumExampleCountPerLeaf: 10,
                    numberOfTrees: 100));

            // Train the model
            var model = pipeline.Fit(split.TrainSet);

            // Evaluate the model
            var predictions = model.Transform(split.TestSet);
            var metrics = _mlContext.Regression.Evaluate(predictions, 
                labelColumnName: "PaymentAmount");

            _logger.LogInformation(
                "Model trained - R²: {RSquared:F4}, MAE: {MAE:F2}, RMSE: {RMSE:F2}",
                metrics.RSquared, metrics.MeanAbsoluteError, metrics.RootMeanSquaredError);

            var result = new PaymentPredictionModel
            {
                Model = model,
                TrainingRecords = claims.Count,
                RSquared = metrics.RSquared,
                MeanAbsoluteError = metrics.MeanAbsoluteError,
                RootMeanSquaredError = metrics.RootMeanSquaredError,
                TrainedDate = DateTime.UtcNow
            };

            return Result<PaymentPredictionModel>.Success(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error training payment prediction model");
            return Result<PaymentPredictionModel>.Failure(
                $"Training failed: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Predicts payment amount for a claim
    /// </summary>
    public Result<PaymentPrediction> PredictPayment(
        PaymentPredictionModel model,
        float chargeAmount,
        float patientResponsibility,
        string providerId,
        string statusCode)
    {
        try
        {
            var predictionEngine = _mlContext.Model.CreatePredictionEngine<ClaimTrainingData, PaymentPredictionOutput>(
                model.Model);

            var input = new ClaimTrainingData
            {
                ChargeAmount = chargeAmount,
                PatientResponsibility = patientResponsibility,
                ProviderId = providerId,
                StatusCode = statusCode
            };

            var prediction = predictionEngine.Predict(input);

            var result = new PaymentPrediction
            {
                PredictedPayment = prediction.PredictedPayment,
                ChargeAmount = chargeAmount,
                ExpectedReimbursementRate = chargeAmount > 0 
                    ? (prediction.PredictedPayment / chargeAmount) * 100 
                    : 0,
                Confidence = CalculateConfidence(model.RSquared)
            };

            return Result<PaymentPrediction>.Success(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error predicting payment");
            return Result<PaymentPrediction>.Failure($"Prediction failed: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Trains a denial risk classification model
    /// </summary>
    public async Task<Result<DenialRiskModel>> TrainDenialRiskModelAsync(
        DateTime startDate,
        DateTime endDate,
        int maxRows = 50000)
    {
        _logger.LogInformation("Training denial risk model");

        try
        {
            var claimsResult = await _claimAccessor.GetByDateRangeAsync(
                startDate, endDate, 1, maxRows);
            
            if (!claimsResult.IsSuccess || claimsResult.Data == null)
            {
                return Result<DenialRiskModel>.Failure("Failed to load training data");
            }

            var trainingData = claimsResult.Data
                .Where(c => c.ClaimChargeAmt.HasValue && c.ClaimPaymentAmt.HasValue)
                .Select(c => new DenialRiskTrainingData
                {
                    ChargeAmount = (float)c.ClaimChargeAmt!.Value,
                    ProviderId = c.ProviderID,
                    StatusCode = c.ClaimStatusCd ?? "UNKNOWN",
                    IsDenied = c.ClaimPaymentAmt == 0 || c.ClaimPaymentAmt == null
                })
                .ToList();

            if (trainingData.Count < 100)
            {
                return Result<DenialRiskModel>.Failure(
                    $"Insufficient training data: {trainingData.Count} records");
            }

            var dataView = _mlContext.Data.LoadFromEnumerable(trainingData);
            var split = _mlContext.Data.TrainTestSplit(dataView, testFraction: 0.2);

            var pipeline = _mlContext.Transforms.Categorical.OneHotEncoding("ProviderIdEncoded", "ProviderId")
                .Append(_mlContext.Transforms.Categorical.OneHotEncoding("StatusCodeEncoded", "StatusCode"))
                .Append(_mlContext.Transforms.Concatenate("Features",
                    "ChargeAmount",
                    "ProviderIdEncoded",
                    "StatusCodeEncoded"))
                .Append(_mlContext.BinaryClassification.Trainers.FastTree(
                    labelColumnName: "IsDenied",
                    numberOfLeaves: 20,
                    minimumExampleCountPerLeaf: 10));

            var model = pipeline.Fit(split.TrainSet);
            var predictions = model.Transform(split.TestSet);
            var metrics = _mlContext.BinaryClassification.Evaluate(predictions, 
                labelColumnName: "IsDenied");

            _logger.LogInformation(
                "Denial risk model trained - Accuracy: {Accuracy:F4}, AUC: {AUC:F4}",
                metrics.Accuracy, metrics.AreaUnderRocCurve);

            var result = new DenialRiskModel
            {
                Model = model,
                TrainingRecords = trainingData.Count,
                Accuracy = metrics.Accuracy,
                AreaUnderRocCurve = metrics.AreaUnderRocCurve,
                TrainedDate = DateTime.UtcNow
            };

            return Result<DenialRiskModel>.Success(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error training denial risk model");
            return Result<DenialRiskModel>.Failure($"Training failed: {ex.Message}", ex);
        }
    }

    private static float CalculateConfidence(double rSquared)
    {
        // Convert R² to confidence percentage
        return (float)(rSquared * 100);
    }
}

// Training data models
public class ClaimTrainingData
{
    [LoadColumn(0)]
    public float ChargeAmount { get; set; }

    [LoadColumn(1)]
    public float PaymentAmount { get; set; }

    [LoadColumn(2)]
    public float PatientResponsibility { get; set; }

    [LoadColumn(3)]
    public string ProviderId { get; set; } = string.Empty;

    [LoadColumn(4)]
    public string StatusCode { get; set; } = string.Empty;
}

public class PaymentPredictionOutput
{
    [ColumnName("Score")]
    public float PredictedPayment { get; set; }
}

public class DenialRiskTrainingData
{
    public float ChargeAmount { get; set; }
    public string ProviderId { get; set; } = string.Empty;
    public string StatusCode { get; set; } = string.Empty;
    public bool IsDenied { get; set; }
}

public class DenialRiskOutput
{
    [ColumnName("PredictedLabel")]
    public bool IsDenied { get; set; }

    [ColumnName("Probability")]
    public float Probability { get; set; }

    [ColumnName("Score")]
    public float Score { get; set; }
}

// Model result classes
public class PaymentPredictionModel
{
    public ITransformer Model { get; set; } = null!;
    public int TrainingRecords { get; set; }
    public double RSquared { get; set; }
    public double MeanAbsoluteError { get; set; }
    public double RootMeanSquaredError { get; set; }
    public DateTime TrainedDate { get; set; }
}

public class PaymentPrediction
{
    public float PredictedPayment { get; set; }
    public float ChargeAmount { get; set; }
    public float ExpectedReimbursementRate { get; set; }
    public float Confidence { get; set; }
}

public class DenialRiskModel
{
    public ITransformer Model { get; set; } = null!;
    public int TrainingRecords { get; set; }
    public double Accuracy { get; set; }
    public double AreaUnderRocCurve { get; set; }
    public DateTime TrainedDate { get; set; }
}
