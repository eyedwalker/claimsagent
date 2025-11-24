namespace ClaimsMLFramework.Domain;

/// <summary>
/// ML Model metadata and performance metrics
/// </summary>
public class MLModelInfo
{
    public string ModelId { get; set; } = Guid.NewGuid().ToString();
    public string ModelName { get; set; } = string.Empty;
    public string ModelType { get; set; } = "XGBoost"; // XGBoost, RandomForest, LightGBM
    public string? CarrierFilter { get; set; } // null = all carriers
    public DateTime TrainedDate { get; set; } = DateTime.UtcNow;
    public string Version { get; set; } = "1.0";
    public string Status { get; set; } = "Training"; // Training, Active, Archived
    
    // Training data info
    public int TrainingSamples { get; set; }
    public int TestSamples { get; set; }
    public DateTime? DataFromDate { get; set; }
    public DateTime? DataToDate { get; set; }
    
    // Performance metrics - Insurance Payment
    public decimal InsPayment_MAE { get; set; }
    public decimal InsPayment_RMSE { get; set; }
    public decimal InsPayment_MAPE { get; set; }
    public decimal InsPayment_R2 { get; set; }
    
    // Performance metrics - Patient Payment
    public decimal PatPayment_MAE { get; set; }
    public decimal PatPayment_RMSE { get; set; }
    public decimal PatPayment_MAPE { get; set; }
    public decimal PatPayment_R2 { get; set; }
    
    // Model files
    public string? InsPaymentModelPath { get; set; }
    public string? PatPaymentModelPath { get; set; }
    public string? FeatureConfigPath { get; set; }
    
    // Additional info
    public int Features { get; set; }
    public string? Notes { get; set; }
}

/// <summary>
/// Request to train a new ML model
/// </summary>
public class TrainModelRequest
{
    public string ModelName { get; set; } = string.Empty;
    public string ModelType { get; set; } = "XGBoost";
    public string? CarrierFilter { get; set; }
    public DateTime? DataFromDate { get; set; }
    public DateTime? DataToDate { get; set; }
    public Dictionary<string, object>? Hyperparameters { get; set; }
}

/// <summary>
/// Test prediction request
/// </summary>
public class TestPredictionRequest
{
    public string ModelId { get; set; } = string.Empty;
    public string CarrierName { get; set; } = string.Empty;
    public string PlanName { get; set; } = string.Empty;
    public string ProcedureCode { get; set; } = string.Empty;
    public int ServiceYear { get; set; }
    public int PatientAge { get; set; }
    public string PatientSex { get; set; } = "U";
    public int ServiceDayOfWeek { get; set; }
    public int ServiceMonth { get; set; }
    public int HasAdjustment { get; set; }
    
    // Historical statistics (required by ML model)
    public double AvgFinalInsPayment { get; set; } = 100.0;
    public double AvgFinalPatPayment { get; set; } = 20.0;
    public double AvgPaymentRate { get; set; } = 0.85;
    public double StdDevInsPayment { get; set; } = 15.0;
    public double OutstandingRate { get; set; } = 0.05;
}

/// <summary>
/// Test prediction result
/// </summary>
public class TestPredictionResult
{
    public decimal PredictedInsPayment { get; set; }
    public decimal PredictedPatPayment { get; set; }
    public decimal Confidence { get; set; }
    public string? ModelUsed { get; set; }
    public Dictionary<string, decimal>? FeatureImportance { get; set; }
}

/// <summary>
/// Model comparison result
/// </summary>
public class ModelComparison
{
    public List<MLModelInfo> Models { get; set; } = new();
    public string ComparisonMetric { get; set; } = "InsPayment_MAE";
    public MLModelInfo? BestModel { get; set; }
    public Dictionary<string, List<decimal>> MetricsByModel { get; set; } = new();
}
