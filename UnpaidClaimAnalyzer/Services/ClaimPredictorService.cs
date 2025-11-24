using System.Net.Http.Json;
using UnpaidClaimAnalyzer.Models;

namespace UnpaidClaimAnalyzer.Services;

public class ClaimPredictorService
{
    private readonly string _serviceUrl;
    private readonly HttpClient _httpClient;

    public ClaimPredictorService(string serviceUrl)
    {
        _serviceUrl = serviceUrl;
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(5)
        };
    }

    public async Task<List<PredictionResult>> GetPredictionsAsync(List<UnpaidClaimRecord> claims)
    {
        try
        {
            // Call Python Flask service that loads the trained ML models
            var response = await _httpClient.PostAsJsonAsync(
                $"{_serviceUrl}/api/predict",
                claims
            );

            response.EnsureSuccessStatusCode();

            var predictions = await response.Content.ReadFromJsonAsync<List<PredictionResult>>();
            return predictions ?? new List<PredictionResult>();
        }
        catch (HttpRequestException)
        {
            throw new Exception("Python ML service is not running. Start the service with: python ml_prediction_service.py");
        }
    }
}
