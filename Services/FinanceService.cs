using LTGDashboard.Models;
using Microsoft.Data.SqlClient;

namespace LTGDashboard.Services;

public interface IFinanceService
{
    Task<List<AccountFinancialRow>> GetPaymentDifferencesAsync(string? search = null);
    Task<List<FinancePeriodSummary>> GetMonthlySummaryAsync();
    Task<List<FinancePeriodSummary>> GetYearlySummaryAsync();
    Task<List<AccountFinancialRow>> GetAccountsForPeriodAsync(int year, int? month);
}

public class FinanceService : IFinanceService
{
    private readonly string _mainConnectionString;
    private readonly ILogger<FinanceService> _logger;

    public FinanceService(IConfiguration configuration, ILogger<FinanceService> logger)
    {
        _mainConnectionString = configuration.GetConnectionString("MainDb")
            ?? throw new InvalidOperationException("MainDb connection string not configured");
        _logger = logger;
    }

    // ==================== PAYMENT DIFFERENCES ====================

    public async Task<List<AccountFinancialRow>> GetPaymentDifferencesAsync(string? search = null)
    {
        var list = new List<AccountFinancialRow>();

        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var searchClause = "";
            if (!string.IsNullOrWhiteSpace(search))
            {
                searchClause = @" AND (
                    u.[first_name] LIKE @Search OR
                    u.[user_name] LIKE @Search OR
                    u.[email] LIKE @Search OR
                    u.[CompanyName] LIKE @Search)";
            }

            var query = $@"
                SELECT u.[user_id_pk], u.[first_name], u.[user_name], u.[email],
                       u.[CompanyName], u.[SalespersonName], u.[user_status],
                       u.[data_entered_date], u.[expiry_date],
                       ISNULL(u.[finalAmount], 0) AS Expected,
                       ISNULL(u.[paid_amount], 0) AS Paid
                FROM [um_v2.1].[dbo].[tbl_um_user] u
                WHERE u.[demo] = 0
                  AND ISNULL(u.[account_type], 'Paid') = 'Paid'
                  AND ISNULL(u.[finalAmount], 0) <> ISNULL(u.[paid_amount], 0)
                  {searchClause}
                ORDER BY ABS(ISNULL(u.[finalAmount], 0) - ISNULL(u.[paid_amount], 0)) DESC,
                         u.[user_id_pk] DESC";

            using var cmd = new SqlCommand(query, conn);
            if (!string.IsNullOrWhiteSpace(search))
                cmd.Parameters.AddWithValue("@Search", $"%{search}%");

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(MapRow(reader));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting payment differences");
        }

        return list;
    }

    // ==================== MONTHLY ====================

    public async Task<List<FinancePeriodSummary>> GetMonthlySummaryAsync()
    {
        var list = new List<FinancePeriodSummary>();

        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            const string query = @"
                SELECT YEAR(u.[data_entered_date]) AS [Year],
                       MONTH(u.[data_entered_date]) AS [Month],
                       COUNT(*) AS Accounts,
                       SUM(ISNULL(u.[finalAmount], 0)) AS Expected,
                       SUM(ISNULL(u.[paid_amount], 0)) AS Paid
                FROM [um_v2.1].[dbo].[tbl_um_user] u
                WHERE u.[data_entered_date] IS NOT NULL
                  AND u.[demo] = 0
                  AND ISNULL(u.[account_type], 'Paid') = 'Paid'
                GROUP BY YEAR(u.[data_entered_date]), MONTH(u.[data_entered_date])
                ORDER BY [Year] DESC, [Month] DESC";

            using var cmd = new SqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var year = Convert.ToInt32(reader["Year"]);
                var month = Convert.ToInt32(reader["Month"]);

                list.Add(new FinancePeriodSummary
                {
                    Year = year,
                    Month = month,
                    Period = new DateTime(year, month, 1).ToString("MMM yyyy"),
                    Accounts = Convert.ToInt32(reader["Accounts"]),
                    Expected = reader["Expected"] != DBNull.Value
                        ? Convert.ToDecimal(reader["Expected"]) : 0,
                    Paid = reader["Paid"] != DBNull.Value
                        ? Convert.ToDecimal(reader["Paid"]) : 0
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting monthly finance summary");
        }

        return list;
    }

    // ==================== YEARLY ====================

    public async Task<List<FinancePeriodSummary>> GetYearlySummaryAsync()
    {
        var list = new List<FinancePeriodSummary>();

        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            const string query = @"
                SELECT YEAR(u.[data_entered_date]) AS [Year],
                       COUNT(*) AS Accounts,
                       SUM(ISNULL(u.[finalAmount], 0)) AS Expected,
                       SUM(ISNULL(u.[paid_amount], 0)) AS Paid
                FROM [um_v2.1].[dbo].[tbl_um_user] u
                WHERE u.[data_entered_date] IS NOT NULL
                  AND u.[demo] = 0
                  AND ISNULL(u.[account_type], 'Paid') = 'Paid'
                GROUP BY YEAR(u.[data_entered_date])
                ORDER BY [Year] DESC";

            using var cmd = new SqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var year = Convert.ToInt32(reader["Year"]);

                list.Add(new FinancePeriodSummary
                {
                    Year = year,
                    Month = null,
                    Period = year.ToString(),
                    Accounts = Convert.ToInt32(reader["Accounts"]),
                    Expected = reader["Expected"] != DBNull.Value
                        ? Convert.ToDecimal(reader["Expected"]) : 0,
                    Paid = reader["Paid"] != DBNull.Value
                        ? Convert.ToDecimal(reader["Paid"]) : 0
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting yearly finance summary");
        }

        return list;
    }

    // ==================== ACCOUNTS FOR A PERIOD ====================

    public async Task<List<AccountFinancialRow>> GetAccountsForPeriodAsync(int year, int? month)
    {
        var list = new List<AccountFinancialRow>();

        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            const string query = @"
                SELECT u.[user_id_pk], u.[first_name], u.[user_name], u.[email],
                       u.[CompanyName], u.[SalespersonName], u.[user_status],
                       u.[data_entered_date], u.[expiry_date],
                       ISNULL(u.[finalAmount], 0) AS Expected,
                       ISNULL(u.[paid_amount], 0) AS Paid
                FROM [um_v2.1].[dbo].[tbl_um_user] u
                WHERE u.[data_entered_date] IS NOT NULL
                  AND u.[demo] = 0
                  AND ISNULL(u.[account_type], 'Paid') = 'Paid'
                  AND YEAR(u.[data_entered_date]) = @Year
                  AND (@Month IS NULL OR MONTH(u.[data_entered_date]) = @Month)
                ORDER BY u.[data_entered_date] DESC, u.[user_id_pk] DESC";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Year", year);
            cmd.Parameters.AddWithValue("@Month", (object?)month ?? DBNull.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(MapRow(reader));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting finance accounts for period");
        }

        return list;
    }

    // ==================== MAPPING ====================

    private static AccountFinancialRow MapRow(SqlDataReader reader) => new()
    {
        UserId = Convert.ToInt32(reader["user_id_pk"]),
        FirstName = reader["first_name"]?.ToString() ?? "",
        UserName = reader["user_name"]?.ToString() ?? "",
        Email = reader["email"]?.ToString() ?? "",
        CompanyName = reader["CompanyName"]?.ToString(),
        SalespersonName = reader["SalespersonName"]?.ToString(),
        UserStatus = reader["user_status"] != DBNull.Value
            && Convert.ToBoolean(reader["user_status"]),
        DataEnteredDate = reader["data_entered_date"] as DateTime?,
        ExpiryDate = reader["expiry_date"] as DateTime?,
        Expected = reader["Expected"] != DBNull.Value
            ? Convert.ToDecimal(reader["Expected"]) : 0,
        Paid = reader["Paid"] != DBNull.Value
            ? Convert.ToDecimal(reader["Paid"]) : 0
    };
}