using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Serilog;
using ClaimsMLFramework.Examples;

// Configure Serilog
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console()
    .CreateLogger();

var loggerFactory = LoggerFactory.Create(builder =>
{
    builder.AddSerilog();
});

var logger = loggerFactory.CreateLogger<Program>();

// Load configuration
var configuration = new ConfigurationBuilder()
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
    .Build();

var connectionString = configuration.GetConnectionString("BlinkDatabase");

if (string.IsNullOrEmpty(connectionString))
{
    Console.WriteLine("Error: Connection string not found in appsettings.json");
    return;
}

Console.Clear();
Console.WriteLine("╔════════════════════════════════════════════════════════════════╗");
Console.WriteLine("║          CLAIMS ML FRAMEWORK - INTERACTIVE CONSOLE             ║");
Console.WriteLine("╚════════════════════════════════════════════════════════════════╝\n");

bool running = true;

while (running)
{
    Console.WriteLine("\nSelect an option:");
    Console.WriteLine("  1. Run Claims Analysis (Payment Patterns, Procedures, Anomalies)");
    Console.WriteLine("  2. Train ML Models (Payment Prediction & Denial Risk)");
    Console.WriteLine("  3. Generate Comprehensive Insights Report");
    Console.WriteLine("  4. Export Data to CSV");
    Console.WriteLine("  5. Exit");
    Console.Write("\nEnter your choice (1-5): ");

    var choice = Console.ReadLine();

    try
    {
        switch (choice)
        {
            case "1":
                Console.Clear();
                await AnalysisExample.RunAsync(connectionString, logger);
                break;

            case "2":
                Console.Clear();
                await MLTrainingExample.RunAsync(connectionString, logger);
                break;

            case "3":
                Console.Clear();
                await ComprehensiveReportExample.RunAsync(connectionString, logger);
                break;

            case "4":
                Console.Clear();
                await DataExportExample.RunAsync(connectionString, logger);
                break;

            case "5":
                running = false;
                Console.WriteLine("\nExiting... Goodbye!");
                break;

            default:
                Console.WriteLine("\nInvalid choice. Please select 1-5.");
                break;
        }
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Error executing operation");
        Console.WriteLine($"\nError: {ex.Message}");
        Console.WriteLine("Press any key to continue...");
        Console.ReadKey();
    }

    if (running && choice != null && new[] { "1", "2", "3", "4" }.Contains(choice))
    {
        Console.WriteLine("\nPress any key to return to menu...");
        Console.ReadKey();
        Console.Clear();
        Console.WriteLine("╔════════════════════════════════════════════════════════════════╗");
        Console.WriteLine("║          CLAIMS ML FRAMEWORK - INTERACTIVE CONSOLE             ║");
        Console.WriteLine("╚════════════════════════════════════════════════════════════════╝\n");
    }
}

Log.CloseAndFlush();
