using ClaimsMLFramework.Domain;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Text.Json;
using System.Net.Http.Json;

namespace ClaimsMLFramework.Application.Services;

/// <summary>
/// Service for managing ML model training, evaluation, and deployment
/// </summary>
public class MLModelService
{
    private readonly ILogger<MLModelService> _logger;
    private readonly string _modelDirectory;
    private readonly string _trainingScriptPath;
    private readonly string _pythonExecutable;
    private readonly HttpClient _httpClient;

    public MLModelService(
        ILogger<MLModelService> logger,
        string modelDirectory = "../MLModelTraining/models",
        string trainingScriptPath = "../MLModelTraining/train_payment_models.py",
        string pythonExecutable = "/usr/bin/python3")
    {
        _logger = logger;
        _modelDirectory = modelDirectory;
        _trainingScriptPath = trainingScriptPath;
        _pythonExecutable = pythonExecutable;
        _httpClient = new HttpClient { BaseAddress = new Uri("http://localhost:5001") };
    }

    /// <summary>
    /// Train a new ML model
    /// </summary>
    public async Task<Result<string>> TrainModelAsync(TrainModelRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Starting model training: {ModelName}", request.ModelName);

            // Prepare training script arguments
            var args = $"\"{_trainingScriptPath}\"";
            
            if (!string.IsNullOrEmpty(request.CarrierFilter))
            {
                args += $" --carrier \"{request.CarrierFilter}\"";
            }

            _logger.LogInformation("Executing: {Python} {Args}", _pythonExecutable, args);

            // Execute Python training script
            var startInfo = new ProcessStartInfo
            {
                FileName = _pythonExecutable,
                Arguments = args,
                WorkingDirectory = Path.GetDirectoryName(_trainingScriptPath),
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = new Process { StartInfo = startInfo };
            
            var outputBuilder = new System.Text.StringBuilder();
            var errorBuilder = new System.Text.StringBuilder();

            process.OutputDataReceived += (sender, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    _logger.LogInformation("Training: {Output}", e.Data);
                    outputBuilder.AppendLine(e.Data);
                }
            };

            process.ErrorDataReceived += (sender, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    _logger.LogWarning("Training Error: {Error}", e.Data);
                    errorBuilder.AppendLine(e.Data);
                }
            };

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            // Wait with cancellation support
            while (!process.HasExited)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    process.Kill();
                    return Result<string>.Failure("Training cancelled by user");
                }
                await Task.Delay(1000, cancellationToken);
            }

            if (process.ExitCode != 0)
            {
                var error = errorBuilder.ToString();
                _logger.LogError("Training failed with exit code {ExitCode}: {Error}", process.ExitCode, error);
                return Result<string>.Failure($"Training failed: {error}");
            }

            var modelId = $"{request.ModelName}_{DateTime.UtcNow:yyyyMMdd_HHmmss}";
            _logger.LogInformation("Model training completed: {ModelId}", modelId);

            return Result<string>.Success(modelId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to train model");
            return Result<string>.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Get all trained models
    /// </summary>
    public async Task<Result<List<MLModelInfo>>> GetModelsAsync()
    {
        try
        {
            var models = new List<MLModelInfo>();
            
            // Check if model directory exists
            if (!Directory.Exists(_modelDirectory))
            {
                _logger.LogWarning("Model directory not found: {Directory}", _modelDirectory);
                return Result<List<MLModelInfo>>.Success(models);
            }

            // Look for model metadata files
            var metadataFiles = Directory.GetFiles(_modelDirectory, "*_metadata.json");
            
            foreach (var metadataFile in metadataFiles)
            {
                try
                {
                    var json = await File.ReadAllTextAsync(metadataFile);
                    var model = JsonSerializer.Deserialize<MLModelInfo>(json);
                    if (model != null)
                    {
                        models.Add(model);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to load model metadata from {File}", metadataFile);
                }
            }

            // If no metadata files, try to infer from model files
            if (!models.Any())
            {
                models = await InferModelsFromFilesAsync();
            }

            _logger.LogInformation("Found {Count} trained models", models.Count);
            return Result<List<MLModelInfo>>.Success(models.OrderByDescending(m => m.TrainedDate).ToList());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get models");
            return Result<List<MLModelInfo>>.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Infer model information from existing model files
    /// </summary>
    private async Task<List<MLModelInfo>> InferModelsFromFilesAsync()
    {
        var models = new List<MLModelInfo>();

        try
        {
            var insModelFiles = Directory.GetFiles(_modelDirectory, "ins_payment_model*.pkl");
            
            foreach (var insModelFile in insModelFiles)
            {
                var fileName = Path.GetFileName(insModelFile);
                var fileInfo = new FileInfo(insModelFile);
                
                var patModelFile = insModelFile.Replace("ins_payment_model", "pat_payment_model");
                if (!File.Exists(patModelFile)) continue;

                // Try to load feature config to get metrics
                var featureConfigFile = Path.Combine(_modelDirectory, "feature_config.json");
                decimal insMAE = 0, insMAPE = 0, insR2 = 0;
                decimal patMAE = 0, patMAPE = 0, patR2 = 0;

                if (File.Exists(featureConfigFile))
                {
                    var configJson = await File.ReadAllTextAsync(featureConfigFile);
                    var config = JsonSerializer.Deserialize<Dictionary<string, object>>(configJson);
                    
                    // Extract metrics if available
                    if (config != null && config.ContainsKey("ins_model_metrics"))
                    {
                        var insMetrics = JsonSerializer.Deserialize<Dictionary<string, decimal>>(config["ins_model_metrics"].ToString()!);
                        if (insMetrics != null)
                        {
                            insMAE = insMetrics.GetValueOrDefault("mae", 0);
                            insMAPE = insMetrics.GetValueOrDefault("mape", 0);
                            insR2 = insMetrics.GetValueOrDefault("r2", 0);
                        }
                    }
                }

                models.Add(new MLModelInfo
                {
                    ModelId = Guid.NewGuid().ToString(),
                    ModelName = Path.GetFileNameWithoutExtension(fileName),
                    ModelType = "XGBoost",
                    TrainedDate = fileInfo.LastWriteTime,
                    Status = "Active",
                    InsPaymentModelPath = insModelFile,
                    PatPaymentModelPath = patModelFile,
                    FeatureConfigPath = featureConfigFile,
                    InsPayment_MAE = insMAE,
                    InsPayment_MAPE = insMAPE,
                    InsPayment_R2 = insR2,
                    PatPayment_MAE = patMAE,
                    PatPayment_MAPE = patMAPE,
                    PatPayment_R2 = patR2
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to infer models from files");
        }

        return models;
    }

    /// <summary>
    /// Test prediction with a model
    /// </summary>
    public async Task<Result<TestPredictionResult>> TestPredictionAsync(TestPredictionRequest request)
    {
        try
        {
            // Call ML service prediction endpoint
            var requestData = new[]
            {
                new
                {
                    request.CarrierName,
                    request.PlanName,
                    request.ProcedureCode,
                    request.ServiceYear,
                    request.PatientAge,
                    request.PatientSex,
                    request.ServiceDayOfWeek,
                    request.ServiceMonth,
                    request.HasAdjustment,
                    request.AvgFinalInsPayment,
                    request.AvgFinalPatPayment,
                    request.AvgPaymentRate,
                    request.StdDevInsPayment,
                    request.OutstandingRate
                }
            };

            // Configure JSON options to preserve PascalCase property names
            var jsonOptions = new System.Text.Json.JsonSerializerOptions
            {
                PropertyNamingPolicy = null // Don't convert to camelCase
            };
            
            _logger.LogInformation("Sending prediction request: {Request}", System.Text.Json.JsonSerializer.Serialize(requestData, jsonOptions));
            
            var response = await _httpClient.PostAsJsonAsync("/api/predict", requestData, jsonOptions);
            
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogError("ML service returned {StatusCode}: {Error}", response.StatusCode, errorContent);
                return Result<TestPredictionResult>.Failure($"ML service returned {response.StatusCode}: {errorContent}");
            }

            var predictions = await response.Content.ReadFromJsonAsync<List<System.Text.Json.JsonElement>>();
            
            if (predictions == null || !predictions.Any())
            {
                return Result<TestPredictionResult>.Failure("No predictions returned");
            }

            var pred = predictions.First();
            
            var result = new TestPredictionResult
            {
                PredictedInsPayment = pred.GetProperty("PredictedInsPayment").GetDecimal(),
                PredictedPatPayment = pred.GetProperty("PredictedPatPayment").GetDecimal(),
                Confidence = pred.TryGetProperty("Confidence", out var conf) ? conf.GetDecimal() : 0.75m,
                ModelUsed = pred.TryGetProperty("Model", out var model) ? model.GetString() : "XGBoost"
            };

            return Result<TestPredictionResult>.Success(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to test prediction");
            return Result<TestPredictionResult>.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Compare multiple models
    /// </summary>
    public async Task<Result<ModelComparison>> CompareModelsAsync(List<string> modelIds, string comparisonMetric = "InsPayment_MAE")
    {
        try
        {
            var allModelsResult = await GetModelsAsync();
            if (!allModelsResult.IsSuccess)
            {
                return Result<ModelComparison>.Failure(allModelsResult.ErrorMessage!);
            }

            var modelsToCompare = allModelsResult.Data!
                .Where(m => modelIds.Contains(m.ModelId))
                .ToList();

            if (!modelsToCompare.Any())
            {
                return Result<ModelComparison>.Failure("No models found for comparison");
            }

            var comparison = new ModelComparison
            {
                Models = modelsToCompare,
                ComparisonMetric = comparisonMetric
            };

            // Determine best model based on metric
            comparison.BestModel = comparisonMetric switch
            {
                "InsPayment_MAE" => modelsToCompare.OrderBy(m => m.InsPayment_MAE).FirstOrDefault(),
                "InsPayment_MAPE" => modelsToCompare.OrderBy(m => m.InsPayment_MAPE).FirstOrDefault(),
                "InsPayment_R2" => modelsToCompare.OrderByDescending(m => m.InsPayment_R2).FirstOrDefault(),
                "PatPayment_MAE" => modelsToCompare.OrderBy(m => m.PatPayment_MAE).FirstOrDefault(),
                _ => modelsToCompare.OrderBy(m => m.InsPayment_MAE).FirstOrDefault()
            };

            return Result<ModelComparison>.Success(comparison);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to compare models");
            return Result<ModelComparison>.Failure(ex.Message);
        }
    }
}
