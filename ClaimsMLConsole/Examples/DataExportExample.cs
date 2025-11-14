using Microsoft.Extensions.Logging;
using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;
using ClaimsMLFramework.Infrastructure.Accessors;

namespace ClaimsMLFramework.Examples;

/// <summary>
/// Example: Exporting claims data to CSV for external analysis
/// </summary>
public static class DataExportExample
{
    public static async Task RunAsync(string connectionString, ILogger logger)
    {
        Console.WriteLine("=== DATA EXPORT EXAMPLE ===\n");

        var loggerFactory = LoggerFactory.Create(b => b.AddConsole());
        
        var claimAccessor = new ClaimInfoAccessor(
            connectionString, 
            loggerFactory.CreateLogger<ClaimInfoAccessor>());
        
        var serviceAccessor = new ClaimServiceAccessor(
            connectionString,
            loggerFactory.CreateLogger<ClaimServiceAccessor>());

        Console.Write("Enter start date (yyyy-MM-dd) or press Enter for last 30 days: ");
        var startDateInput = Console.ReadLine();
        
        var startDate = string.IsNullOrWhiteSpace(startDateInput)
            ? DateTime.Today.AddDays(-30)
            : DateTime.Parse(startDateInput);

        Console.Write("Enter end date (yyyy-MM-dd) or press Enter for today: ");
        var endDateInput = Console.ReadLine();
        
        var endDate = string.IsNullOrWhiteSpace(endDateInput)
            ? DateTime.Today
            : DateTime.Parse(endDateInput);

        Console.WriteLine($"\nExporting data from {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd}...");

        // Export claims
        var claimsResult = await claimAccessor.GetByDateRangeAsync(startDate, endDate, 1, 10000);
        
        if (claimsResult.IsSuccess && claimsResult.Data != null)
        {
            var outputPath = $"/Users/daviwa2@vsp.com/Claims Assistant/claims_export_{startDate:yyyyMMdd}_{endDate:yyyyMMdd}.csv";
            
            var config = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                HasHeaderRecord = true
            };

            await using var writer = new StreamWriter(outputPath);
            await using var csv = new CsvWriter(writer, config);
            
            await csv.WriteRecordsAsync(claimsResult.Data);
            
            Console.WriteLine($"✓ Claims exported to: {outputPath}");
            Console.WriteLine($"  Records: {claimsResult.Data.Count():N0}");
        }
        else
        {
            Console.WriteLine($"Error exporting claims: {claimsResult.ErrorMessage}");
        }

        // Export procedure statistics
        var procStatsResult = await serviceAccessor.GetProcedureStatisticsAsync(100);
        
        if (procStatsResult.IsSuccess && procStatsResult.Data != null)
        {
            var outputPath = $"/Users/daviwa2@vsp.com/Claims Assistant/procedure_statistics_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
            
            var config = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                HasHeaderRecord = true
            };

            await using var writer = new StreamWriter(outputPath);
            await using var csv = new CsvWriter(writer, config);
            
            await csv.WriteRecordsAsync(procStatsResult.Data);
            
            Console.WriteLine($"✓ Procedure statistics exported to: {outputPath}");
            Console.WriteLine($"  Records: {procStatsResult.Data.Count():N0}");
        }
        else
        {
            Console.WriteLine($"Error exporting procedure stats: {procStatsResult.ErrorMessage}");
        }

        Console.WriteLine("\n=== EXPORT COMPLETE ===\n");
    }
}
