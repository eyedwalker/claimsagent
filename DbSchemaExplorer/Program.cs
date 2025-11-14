using Microsoft.Data.SqlClient;
using Dapper;
using System.Text;

Console.WriteLine("Analyzing Views and Functions in blink_copy...");
Console.WriteLine("===============================================\n");

var connectionString = "Server=USAWSSTGWALDB20.awsnonprod.local,1433;Database=blink_copy;User Id=ai_ml;Password=Eyefinity@2025;TrustServerCertificate=True;Encrypt=True;";

try
{
    await using var connection = new SqlConnection(connectionString);
    await connection.OpenAsync();

    // Get ALL views
    var viewsQuery = @"
        SELECT 
            SCHEMA_NAME(schema_id) AS SchemaName,
            name AS ViewName,
            create_date AS CreatedDate,
            modify_date AS ModifiedDate
        FROM sys.views
        ORDER BY name";

    var allViews = await connection.QueryAsync<dynamic>(viewsQuery);
    
    // Get ALL functions
    var functionsQuery = @"
        SELECT 
            SCHEMA_NAME(schema_id) AS SchemaName,
            name AS FunctionName,
            type_desc AS FunctionType,
            create_date AS CreatedDate,
            modify_date AS ModifiedDate
        FROM sys.objects
        WHERE type IN ('FN', 'IF', 'TF')  -- Scalar, Inline Table, Table-valued
        ORDER BY name";

    var allFunctions = await connection.QueryAsync<dynamic>(functionsQuery);
    
    Console.WriteLine($"Total Views: {allViews.Count()}");
    Console.WriteLine($"Total Functions: {allFunctions.Count()}");
    Console.WriteLine($"\nAnalyzing billing/claim related views and functions...\n");
    
    var relevantViews = allViews.Where(v => 
        ((string)v.ViewName).ToLower().Contains("billing") ||
        ((string)v.ViewName).ToLower().Contains("claim") ||
        ((string)v.ViewName).ToLower().Contains("transaction") ||
        ((string)v.ViewName).ToLower().Contains("payment") ||
        ((string)v.ViewName).ToLower().Contains("ar")
    ).ToList();
    
    var relevantFunctions = allFunctions.Where(f => 
        ((string)f.FunctionName).ToLower().Contains("billing") ||
        ((string)f.FunctionName).ToLower().Contains("claim") ||
        ((string)f.FunctionName).ToLower().Contains("transaction") ||
        ((string)f.FunctionName).ToLower().Contains("payment") ||
        ((string)f.FunctionName).ToLower().Contains("ar")
    ).ToList();
    
    Console.WriteLine($"Relevant Views: {relevantViews.Count}");
    Console.WriteLine($"Relevant Functions: {relevantFunctions.Count}\n");
    
    var outputFile = "/Users/daviwa2@vsp.com/Claims Assistant/views_and_functions_analysis.txt";
    var sb = new StringBuilder();
    
    sb.AppendLine("VIEWS AND FUNCTIONS ANALYSIS - blink_copy Database");
    sb.AppendLine("=".PadRight(80, '='));
    sb.AppendLine();
    
    // Process VIEWS
    sb.AppendLine("\n### VIEWS ###\n");
    Console.WriteLine("\n=== VIEWS ===\n");
    
    foreach (var view in relevantViews)
    {
        Console.WriteLine($"\n[{view.SchemaName}].{view.ViewName}");
        Console.WriteLine($"  Created: {view.CreatedDate:yyyy-MM-dd}, Modified: {view.ModifiedDate:yyyy-MM-dd}");
        
        sb.AppendLine();
        sb.AppendLine("=".PadRight(80, '='));
        sb.AppendLine($"[{view.SchemaName}].{view.ViewName}");
        sb.AppendLine($"Created: {view.CreatedDate:yyyy-MM-dd}, Modified: {view.ModifiedDate:yyyy-MM-dd}");
        sb.AppendLine("=".PadRight(80, '='));
        sb.AppendLine();
        
        // Get view definition
        var defQuery = "SELECT OBJECT_DEFINITION(OBJECT_ID(@ObjectName)) AS Definition";
        var definition = await connection.QueryFirstOrDefaultAsync<string>(
            defQuery, 
            new { ObjectName = $"{view.SchemaName}.{view.ViewName}" });
        
        if (!string.IsNullOrEmpty(definition))
        {
            // Show first 400 characters in console
            var preview = definition.Length > 400 
                ? definition.Substring(0, 400) + "..." 
                : definition;
            Console.WriteLine($"  {preview.Replace("\r\n", " ").Replace("\n", " ")}");
            
            // Full definition to file
            sb.AppendLine(definition);
        }
        
        sb.AppendLine();
    }
    
    // Process FUNCTIONS
    sb.AppendLine("\n### FUNCTIONS ###\n");
    Console.WriteLine("\n\n=== FUNCTIONS ===\n");
    
    foreach (var func in relevantFunctions)
    {
        Console.WriteLine($"\n[{func.SchemaName}].{func.FunctionName} ({func.FunctionType})");
        Console.WriteLine($"  Created: {func.CreatedDate:yyyy-MM-dd}, Modified: {func.ModifiedDate:yyyy-MM-dd}");
        
        sb.AppendLine();
        sb.AppendLine("=".PadRight(80, '='));
        sb.AppendLine($"[{func.SchemaName}].{func.FunctionName} ({func.FunctionType})");
        sb.AppendLine($"Created: {func.CreatedDate:yyyy-MM-dd}, Modified: {func.ModifiedDate:yyyy-MM-dd}");
        sb.AppendLine("=".PadRight(80, '='));
        sb.AppendLine();
        
        // Get function definition
        var defQuery = "SELECT OBJECT_DEFINITION(OBJECT_ID(@ObjectName)) AS Definition";
        var definition = await connection.QueryFirstOrDefaultAsync<string>(
            defQuery, 
            new { ObjectName = $"{func.SchemaName}.{func.FunctionName}" });
        
        if (!string.IsNullOrEmpty(definition))
        {
            // Show first 400 characters in console
            var preview = definition.Length > 400 
                ? definition.Substring(0, 400) + "..." 
                : definition;
            Console.WriteLine($"  {preview.Replace("\r\n", " ").Replace("\n", " ")}");
            
            // Full definition to file
            sb.AppendLine(definition);
        }
        
        sb.AppendLine();
    }
    
    // Show summary of all views and functions
    Console.WriteLine($"\n\n=== SUMMARY ===");
    Console.WriteLine($"Total Views in DB: {allViews.Count()}");
    Console.WriteLine($"Total Functions in DB: {allFunctions.Count()}");
    Console.WriteLine($"Relevant Views: {relevantViews.Count}");
    Console.WriteLine($"Relevant Functions: {relevantFunctions.Count}");

    await File.WriteAllTextAsync(outputFile, sb.ToString());
    Console.WriteLine($"\n\nFull analysis exported to: {outputFile}");
}
catch (Exception ex)
{
    Console.WriteLine($"Error: {ex.Message}");
    Console.WriteLine($"Stack: {ex.StackTrace}");
}
