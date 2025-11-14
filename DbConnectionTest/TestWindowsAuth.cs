using Microsoft.Data.SqlClient;

public static class WindowsAuthTest
{
    public static async Task TestAsync()
    {
        Console.WriteLine("\nTesting with Windows Authentication...");
        Console.WriteLine("======================================");
        
        var connectionString = "Server=USAWSSTGWALDB20.awsnonprod.local;Database=blink;Integrated Security=True;TrustServerCertificate=True;Encrypt=True;";
        
        try
        {
            await using var connection = new SqlConnection(connectionString);
            Console.WriteLine("Attempting to open connection with Windows Auth...");
            await connection.OpenAsync();
            
            Console.WriteLine("✓ Connection successful with Windows Authentication!");
            Console.WriteLine($"  Database: {connection.Database}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"✗ Windows Auth Error: {ex.Message}");
        }
    }
}
