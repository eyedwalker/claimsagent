using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using ClaimsMLFramework.Domain.Results;

namespace ClaimsMLFramework.Infrastructure.Accessors;

/// <summary>
/// Base accessor providing common database access functionality
/// Pure data access layer - no business logic
/// </summary>
public abstract class BaseAccessor
{
    protected readonly string _connectionString;
    protected readonly ILogger _logger;

    protected BaseAccessor(string connectionString, ILogger logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    /// <summary>
    /// Executes a database operation with error handling and logging
    /// </summary>
    protected async Task<Result<T>> ExecuteAsync<T>(
        Func<SqlConnection, Task<T>> operation,
        string operationName)
    {
        try
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            var result = await operation(connection);
            
            _logger.LogDebug("Successfully executed {OperationName}", operationName);
            return Result<T>.Success(result);
        }
        catch (SqlException ex)
        {
            _logger.LogError(ex, "SQL error in {OperationName}: {Message}", operationName, ex.Message);
            return Result<T>.Failure($"Database error in {operationName}: {ex.Message}", ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in {OperationName}: {Message}", operationName, ex.Message);
            return Result<T>.Failure($"Error in {operationName}: {ex.Message}", ex);
        }
    }
}
