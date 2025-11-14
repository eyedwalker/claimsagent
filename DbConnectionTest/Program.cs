using Microsoft.Data.SqlClient;

Console.WriteLine("Testing SQL Server Connection...");
Console.WriteLine("=================================");
Console.WriteLine("Server: USAWSSTGWALDB20.awsnonprod.local");
Console.WriteLine("Database: blink_copy (more records)");
Console.WriteLine();

// Using standard port with blink_copy database
var connectionString = "Server=USAWSSTGWALDB20.awsnonprod.local,1433;Database=blink_copy;User Id=ai_ml;Password=Eyefinity@2025;TrustServerCertificate=True;Encrypt=True;";

try
{
    await using var connection = new SqlConnection(connectionString);
    
    Console.WriteLine("Attempting to open connection...");
    await connection.OpenAsync();
    
    Console.WriteLine("✓ Connection successful!");
    Console.WriteLine($"  Server Version: {connection.ServerVersion}");
    Console.WriteLine($"  Database: {connection.Database}");
    Console.WriteLine($"  Data Source: {connection.DataSource}");
    
    // Test a simple query
    await using var command = new SqlCommand("SELECT @@VERSION AS SqlVersion, DB_NAME() AS CurrentDB", connection);
    await using var reader = await command.ExecuteReaderAsync();
    
    if (await reader.ReadAsync())
    {
        Console.WriteLine($"\n  SQL Server Info:");
        Console.WriteLine($"  {reader["SqlVersion"]}");
        Console.WriteLine($"\n  Current Database: {reader["CurrentDB"]}");
    }
    
    Console.WriteLine("\n✓ Database is accessible and responsive");
}
catch (SqlException ex)
{
    Console.WriteLine($"✗ SQL Error: {ex.Message}");
    Console.WriteLine($"  Error Number: {ex.Number}");
    Console.WriteLine($"  State: {ex.State}");
}
catch (Exception ex)
{
    Console.WriteLine($"✗ Error: {ex.Message}");
}

Console.WriteLine("\nPress any key to exit...");
