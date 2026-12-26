using LTGDashboard.Models;
using Microsoft.Data.SqlClient;

namespace LTGDashboard.Services;

public interface IUserService
{
    Task<DashboardViewModel> GetDashboardCountsAsync(int? salespersonId = null);
    Task<(List<User> Users, int TotalCount)> GetUsersAsync(
        string mode, string? search, int page, int pageSize, int? salespersonId = null);
    Task<User?> GetUserByIdAsync(int userId, int? salespersonId = null);
    Task<List<ModuleInfo>> GetModulesAsync();
    Task<List<Salesperson>> GetSalespersonsAsync();

    // Admin: all salespersons (including inactive)
    Task<List<Salesperson>> GetAllSalespersonsAsync();
    Task<bool> CreateSalespersonAsync(string name, string username, string password);

    // Admin: change a salesperson password
    Task<bool> UpdateSalespersonPasswordAsync(int salespersonId, string newPassword);

    // Admin: enable/disable a salesperson login
    Task<bool> UpdateSalespersonStatusAsync(int salespersonId, bool isActive);

    // Dashboard: currently online client users (scoped for salespersons)
    Task<List<OnlineUser>> GetOnlineUsersAsync(int? salespersonId = null);

    // Print log
    Task<List<PrintLog>> GetPrintLogAsync(int userId);

    // Expiring soon (for dashboard)
    Task<List<User>> GetExpiringSoonAsync(int? salespersonId = null, int days = 7);
    Task<int> GetExpiringSoonCountAsync(int? salespersonId = null, int days = 7);
    Task<bool> UpdateUserAsync(User user);
    Task<bool> UpdateUserStatusAsync(int userId, bool status);
    Task<bool> UpdateUserAccountTypeAsync(int userId, string accountType);
    Task<bool> DeleteUserAsync(int userId);
    Task<bool> UpdateUserFeaturesAsync(int userId, Dictionary<string, bool> features);
    Task<bool> UpdateUserFinancialsAsync(int userId, decimal finalAmount, decimal paidAmount);
    Task<bool> ActivateUserAsync(int userId, int durationMonths, bool isDemo,
        Dictionary<string, bool> features, decimal finalAmount, decimal paidAmount);
    Task<bool> RenewUserAsync(int userId, int durationMonths, bool isDemo,
    DateTime baseDate, decimal finalAmount, decimal paidAmount);
    // Pending users
    Task<(List<PendingUser> Users, int TotalCount)> GetPendingUsersAsync(
        string? search, int page, int pageSize);
    Task<PendingUser?> GetPendingUserByIdAsync(int uniqueId);
    Task<bool> TransferPendingUserAsync(
    int uniqueId,
    decimal paidAmount,
    bool isDemo,
    int? salespersonId = null,
    string accountType = "Paid");

    Task<bool> DeletePendingUserAsync(int uniqueId);

    // History
    Task<List<PasswordResetLog>> GetPasswordResetHistoryAsync(int userId);
    Task<List<LoginHistory>> GetLoginHistoryAsync(int userId);

    // Expire overdue accounts
    Task ExpireOverdueAccountsAsync();
}

public class UserService : IUserService
{
    private readonly string _mainConnectionString;
    private readonly string _registrationConnectionString;
    private readonly ILogger<UserService> _logger;

    public UserService(IConfiguration configuration, ILogger<UserService> logger)
    {
        _mainConnectionString = configuration.GetConnectionString("MainDb")
            ?? throw new InvalidOperationException("MainDb connection string not configured");
        _registrationConnectionString = configuration.GetConnectionString("RegistrationDb")
            ?? throw new InvalidOperationException("RegistrationDb connection string not configured");
        _logger = logger;
    }

    // ==================== DASHBOARD ====================
    public async Task<DashboardViewModel> GetDashboardCountsAsync(int? salespersonId = null)
    {
        var model = new DashboardViewModel();

        var scope = salespersonId.HasValue
            ? " AND salesperson_id_fk = @SalespersonId"
            : "";

        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            model.ActiveUsers = await GetScalarAsync(conn,
                $"SELECT COUNT(*) FROM tbl_um_user WHERE user_status = 1 AND demo = 0{scope}",
                salespersonId);

            model.UnusedDemos = await GetScalarAsync(conn,
                $"SELECT COUNT(*) FROM tbl_um_user WHERE demo = 1 AND data_entered_date IS NULL{scope}",
                salespersonId);

            model.ExpiredUsers = await GetScalarAsync(conn,
                $"SELECT COUNT(*) FROM tbl_um_user WHERE user_status = 0{scope}",
                salespersonId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting dashboard counts");
        }

        try
        {
            using var regConn = new SqlConnection(_registrationConnectionString);
            await regConn.OpenAsync();
            model.PendingUsers = await GetScalarAsync(regConn,
                "SELECT COUNT(*) FROM registration_online");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting pending user count");
        }

        return model;
    }

    private static async Task<int> GetScalarAsync(SqlConnection conn, string query,
        int? salespersonId = null)
    {
        using var cmd = new SqlCommand(query, conn);
        if (salespersonId.HasValue)
            cmd.Parameters.AddWithValue("@SalespersonId", salespersonId.Value);

        var result = await cmd.ExecuteScalarAsync();
        return result != null ? Convert.ToInt32(result) : 0;
    }

    // ==================== USERS ====================
    public async Task<(List<User> Users, int TotalCount)> GetUsersAsync(
        string mode, string? search, int page, int pageSize, int? salespersonId = null)
    {
        var users = new List<User>();
        int totalCount = 0;

        var whereClause = mode switch
        {
            "Current" => "u.[user_status] = 1 AND u.[data_entered_date] IS NOT NULL",
            "Expired" => "u.[user_status] = 0",
            "UnusedDemos" => "u.[user_status] = 1 AND u.[demo] = 1 AND u.[data_entered_date] IS NULL",
            _ => "u.[user_status] = 1"
        };

        var searchClause = "";
        if (!string.IsNullOrWhiteSpace(search))
        {
            searchClause = @" AND (
                u.[first_name] LIKE @Search OR
                u.[user_name] LIKE @Search OR
                u.[email] LIKE @Search OR
                u.[CompanyName] LIKE @Search OR
                u.[phone] LIKE @Search)";
        }

        var scopeClause = salespersonId.HasValue
            ? " AND u.[salesperson_id_fk] = @SalespersonId"
            : "";

        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var countQuery = $@"
                SELECT COUNT(*)
                FROM [um_v2.1].[dbo].[tbl_um_user] u
                WHERE {whereClause}{searchClause}{scopeClause}";

            using (var countCmd = new SqlCommand(countQuery, conn))
            {
                if (!string.IsNullOrWhiteSpace(search))
                    countCmd.Parameters.AddWithValue("@Search", $"%{search}%");
                if (salespersonId.HasValue)
                    countCmd.Parameters.AddWithValue("@SalespersonId", salespersonId.Value);

                totalCount = Convert.ToInt32(await countCmd.ExecuteScalarAsync());
            }
            var orderBy = mode == "Expired"
    ? "ORDER BY COALESCE(u.[disabled_date], u.[expiry_date], u.[data_entered_date]) DESC, u.[user_id_pk] DESC"
    : "ORDER BY u.[data_entered_date] DESC, u.[user_id_pk] DESC";

            var query = $@"
                SELECT
                    u.[user_id_pk], u.[first_name], u.[user_name], u.[email], u.[phone],
                    u.[CompanyName], u.[SalespersonName], u.[salesperson_id_fk],
                    u.[data_entered_date], u.[expiry_date], u.[disabled_date],
                    u.[user_status], u.[demo], u.[account_type], u.[finalAmount], u.[paid_amount],
                    ISNULL(p.[read_incometax], 0) AS read_incometax,
                    ISNULL(p.[read_wht], 0) AS read_wht,
                    ISNULL(p.[read_stax], 0) AS read_stax,
                    ISNULL(p.[read_sst], 0) AS read_sst,
                    ISNULL(p.[read_fed], 0) AS read_fed,
                    ISNULL(p.[read_customs], 0) AS read_customs,
                    ISNULL(p.[read_company], 0) AS read_company,
                    ISNULL(p.[read_intellectual], 0) AS read_intellectual,
                    ISNULL(p.[read_itr], 0) AS read_itr
                FROM [um_v2.1].[dbo].[tbl_um_user] u
                LEFT JOIN [um_v2.1].[dbo].[tbl_um_privilege] p
                    ON u.[user_id_pk] = p.[user_id_fk]
                WHERE {whereClause}{searchClause}{scopeClause}
                {orderBy}
                OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";

            using var cmd = new SqlCommand(query, conn);
            if (!string.IsNullOrWhiteSpace(search))
                cmd.Parameters.AddWithValue("@Search", $"%{search}%");
            if (salespersonId.HasValue)
                cmd.Parameters.AddWithValue("@SalespersonId", salespersonId.Value);
            cmd.Parameters.AddWithValue("@Offset", (page - 1) * pageSize);
            cmd.Parameters.AddWithValue("@PageSize", pageSize);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                users.Add(MapUser(reader));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting users for mode: {Mode}", mode);
        }

        return (users, totalCount);
    }

    private static User MapUser(SqlDataReader reader)
    {
        return new User
        {
            UserId = Convert.ToInt32(reader["user_id_pk"]),
            FirstName = reader["first_name"]?.ToString() ?? "",
            UserName = reader["user_name"]?.ToString() ?? "",
            Email = reader["email"]?.ToString() ?? "",
            Phone = reader["phone"]?.ToString(),
            CompanyName = reader["CompanyName"]?.ToString(),
            SalespersonName = reader["SalespersonName"]?.ToString(),
            SalespersonId = reader["salesperson_id_fk"] != DBNull.Value
                ? Convert.ToInt32(reader["salesperson_id_fk"]) : null,
            DataEnteredDate = reader["data_entered_date"] as DateTime?,
            ExpiryDate = reader["expiry_date"] as DateTime?,
            DisabledDate = reader["disabled_date"] as DateTime?,
            UserStatus = reader["user_status"] != DBNull.Value
                && Convert.ToBoolean(reader["user_status"]),
            Demo = reader["demo"] != DBNull.Value && Convert.ToBoolean(reader["demo"]),
            AccountType = reader["account_type"] != DBNull.Value
    ? reader["account_type"].ToString() ?? "Paid"
    : "Paid",
            FinalAmount = reader["finalAmount"] != DBNull.Value
                ? Convert.ToDecimal(reader["finalAmount"]) : 0,
            PaidAmount = reader["paid_amount"] != DBNull.Value
                ? Convert.ToDecimal(reader["paid_amount"]) : 0,
            ReadIncomeTax = Convert.ToBoolean(reader["read_incometax"]),
            ReadWht = Convert.ToBoolean(reader["read_wht"]),
            ReadStax = Convert.ToBoolean(reader["read_stax"]),
            ReadSst = Convert.ToBoolean(reader["read_sst"]),
            ReadFed = Convert.ToBoolean(reader["read_fed"]),
            ReadCustoms = Convert.ToBoolean(reader["read_customs"]),
            ReadCompany = Convert.ToBoolean(reader["read_company"]),
            ReadIntellectual = Convert.ToBoolean(reader["read_intellectual"]),
            ReadItr = Convert.ToBoolean(reader["read_itr"])
        };
    }

    public async Task<User?> GetUserByIdAsync(int userId, int? salespersonId = null)
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var scopeClause = salespersonId.HasValue
                ? " AND u.[salesperson_id_fk] = @SalespersonId"
                : "";

            var query = $@"
                SELECT
                    u.[user_id_pk], u.[first_name], u.[user_name], u.[email], u.[phone],
                    u.[CompanyName], u.[SalespersonName], u.[salesperson_id_fk],
                    u.[data_entered_date], u.[expiry_date], u.[disabled_date],
                    u.[user_status], u.[demo], u.[account_type], u.[finalAmount], u.[paid_amount],
                    ISNULL(p.[read_incometax], 0) AS read_incometax,
                    ISNULL(p.[read_wht], 0) AS read_wht,
                    ISNULL(p.[read_stax], 0) AS read_stax,
                    ISNULL(p.[read_sst], 0) AS read_sst,
                    ISNULL(p.[read_fed], 0) AS read_fed,
                    ISNULL(p.[read_customs], 0) AS read_customs,
                    ISNULL(p.[read_company], 0) AS read_company,
                    ISNULL(p.[read_intellectual], 0) AS read_intellectual,
                    ISNULL(p.[read_itr], 0) AS read_itr
                FROM [um_v2.1].[dbo].[tbl_um_user] u
                LEFT JOIN [um_v2.1].[dbo].[tbl_um_privilege] p
                    ON u.[user_id_pk] = p.[user_id_fk]
                WHERE u.[user_id_pk] = @UserId{scopeClause}";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@UserId", userId);
            if (salespersonId.HasValue)
                cmd.Parameters.AddWithValue("@SalespersonId", salespersonId.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
                return MapUser(reader);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user by id: {UserId}", userId);
        }

        return null;
    }

    public async Task<List<ModuleInfo>> GetModulesAsync()
    {
        var modules = new List<ModuleInfo>();
        try
        {
            using var conn = new SqlConnection(_registrationConnectionString);
            await conn.OpenAsync();

            var query = @"SELECT Id, ModuleName, Charge, PrivilegeColumn, registration_online
                         FROM PricingTable WHERE PrivilegeColumn IS NOT NULL ORDER BY Id";

            using var cmd = new SqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                modules.Add(new ModuleInfo
                {
                    Id = Convert.ToInt32(reader["Id"]),
                    ModuleName = reader["ModuleName"].ToString() ?? "",
                    Charge = Convert.ToDecimal(reader["Charge"]),
                    PrivilegeColumn = reader["PrivilegeColumn"].ToString() ?? "",
                    RegistrationOnlineColumn = reader["registration_online"].ToString() ?? ""
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting modules");
        }
        return modules;
    }

    public async Task<List<Salesperson>> GetSalespersonsAsync()
    {
        var list = new List<Salesperson>();
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            const string query = @"
                SELECT salesperson_id_pk, salesperson_name, login_username, role, is_active
                FROM [um_v2.1].[dbo].[tbl_um_salesperson]
                WHERE is_active = 1 AND role = 'Salesperson'
                ORDER BY salesperson_name";

            using var cmd = new SqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new Salesperson
                {
                    Id = Convert.ToInt32(reader["salesperson_id_pk"]),
                    Name = reader["salesperson_name"]?.ToString() ?? "",
                    Username = reader["login_username"]?.ToString() ?? "",
                    Role = reader["role"]?.ToString() ?? "Salesperson",
                    IsActive = reader["is_active"] != DBNull.Value
                        && Convert.ToBoolean(reader["is_active"])
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting salespersons");
        }
        return list;
    }

    public async Task<bool> UpdateUserAsync(User user)
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var query = @"
                UPDATE [um_v2.1].[dbo].[tbl_um_user] SET
[account_type] = @AccountType,
                    [first_name] = @FirstName,
                    [user_name] = @UserName,
                    [email] = @Email,
                    [phone] = @Phone,
                    [CompanyName] = @CompanyName,
                    [SalespersonName] = @SalespersonName,
                    [salesperson_id_fk] = @SalespersonId,
                    [data_modified_date] = GETDATE()
                WHERE [user_id_pk] = @UserId";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@AccountType",
    string.IsNullOrWhiteSpace(user.AccountType) ? "Paid" : user.AccountType);
            cmd.Parameters.AddWithValue("@UserId", user.UserId);
            cmd.Parameters.AddWithValue("@FirstName", user.FirstName);
            cmd.Parameters.AddWithValue("@UserName", user.UserName);
            cmd.Parameters.AddWithValue("@Email", user.Email);
            cmd.Parameters.AddWithValue("@Phone", (object?)user.Phone ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@CompanyName", (object?)user.CompanyName ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@SalespersonName", (object?)user.SalespersonName ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@SalespersonId", (object?)user.SalespersonId ?? DBNull.Value);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating user: {UserId}", user.UserId);
            return false;
        }
    }
    public async Task<bool> UpdateUserAccountTypeAsync(int userId, string accountType)
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            const string query = @"
            UPDATE [um_v2.1].[dbo].[tbl_um_user]
            SET [account_type] = @AccountType,
                [data_modified_date] = GETDATE()
            WHERE [user_id_pk] = @UserId";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@AccountType",
                string.IsNullOrWhiteSpace(accountType) ? "Paid" : accountType);
            cmd.Parameters.AddWithValue("@UserId", userId);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating account type: {UserId}", userId);
            return false;
        }
    }
    public async Task<bool> UpdateUserStatusAsync(int userId, bool status)
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var userQuery = status
                ? "UPDATE [um_v2.1].[dbo].[tbl_um_user] SET user_status = 1, disabled_date = NULL WHERE user_id_pk = @UserId"
                : "UPDATE [um_v2.1].[dbo].[tbl_um_user] SET user_status = 0, disabled_date = GETDATE() WHERE user_id_pk = @UserId";

            using (var cmd = new SqlCommand(userQuery, conn))
            {
                cmd.Parameters.AddWithValue("@UserId", userId);
                var rows = await cmd.ExecuteNonQueryAsync();
                if (rows == 0) return false;
            }

            if (!status)
            {
                var sessionQuery = @"
                    UPDATE [um_v2.1].[dbo].[tbl_um_user_session]
                    SET [logout_time] = ISNULL([logout_time], GETDATE()),
                        [is_active] = 0
                    WHERE [user_id_pk] = @UserId
                      AND ([logout_time] IS NULL OR [is_active] = 1)";

                using var sessionCmd = new SqlCommand(sessionQuery, conn);
                sessionCmd.Parameters.AddWithValue("@UserId", userId);
                await sessionCmd.ExecuteNonQueryAsync();
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating user status: {UserId}", userId);
            return false;
        }
    }

    public async Task<bool> DeleteUserAsync(int userId)
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            using var tx = conn.BeginTransaction();
            try
            {
                // 1) Replies belonging to this user's reports
                using (var cmd = new SqlCommand(@"
                DELETE pr
                FROM [um_v2.1].[dbo].[tbl_problem_replies] pr
                INNER JOIN [um_v2.1].[dbo].[tbl_problem_reports] r
                    ON pr.report_id = r.report_id
                WHERE r.user_id = @UserId", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    await cmd.ExecuteNonQueryAsync();
                }

                // 2) Reports
                using (var cmd = new SqlCommand(
                    "DELETE FROM [um_v2.1].[dbo].[tbl_problem_reports] WHERE user_id = @UserId", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    await cmd.ExecuteNonQueryAsync();
                }

                // 3) Password reset logs
                using (var cmd = new SqlCommand(
                    "DELETE FROM [um_v2.1].[dbo].[tbl_um_password_reset_log] WHERE user_id_fk = @UserId", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    await cmd.ExecuteNonQueryAsync();
                }

                // 4) Log + privileges
                foreach (var table in new[] { "tbl_um_log", "tbl_um_privilege" })
                {
                    using var cmd = new SqlCommand(
                        $"DELETE FROM [um_v2.1].[dbo].[{table}] WHERE user_id_fk = @UserId", conn, tx);
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    await cmd.ExecuteNonQueryAsync();
                }

                // 5) Sessions (FK is user_id_pk)
                using (var cmd = new SqlCommand(
                    "DELETE FROM [um_v2.1].[dbo].[tbl_um_user_session] WHERE user_id_pk = @UserId", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    await cmd.ExecuteNonQueryAsync();
                }

                // 6) The user
                using (var cmd = new SqlCommand(
                    "DELETE FROM [um_v2.1].[dbo].[tbl_um_user] WHERE user_id_pk = @UserId", conn, tx))
                {
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    await cmd.ExecuteNonQueryAsync();
                }

                tx.Commit();
                return true;
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting user: {UserId}", userId);
            return false;
        }
    }

    public async Task<bool> UpdateUserFeaturesAsync(int userId, Dictionary<string, bool> features)
    {
        if (features.Count == 0) return true;

        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var setClauses = string.Join(", ", features.Keys.Select(k => $"[{k}] = @{k}"));
            var query = $"UPDATE [um_v2.1].[dbo].[tbl_um_privilege] SET {setClauses} WHERE user_id_fk = @UserId";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@UserId", userId);
            foreach (var kvp in features)
                cmd.Parameters.AddWithValue($"@{kvp.Key}", kvp.Value);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating user features: {UserId}", userId);
            return false;
        }
    }

    public async Task<bool> UpdateUserFinancialsAsync(int userId, decimal finalAmount, decimal paidAmount)
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var query = @"UPDATE [um_v2.1].[dbo].[tbl_um_user]
                         SET finalAmount = @Final, paid_amount = @Paid
                         WHERE user_id_pk = @UserId";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@UserId", userId);
            cmd.Parameters.AddWithValue("@Final", finalAmount);
            cmd.Parameters.AddWithValue("@Paid", paidAmount);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating user financials: {UserId}", userId);
            return false;
        }
    }

    public async Task<bool> ActivateUserAsync(int userId, int durationMonths, bool isDemo,
        Dictionary<string, bool> features, decimal finalAmount, decimal paidAmount)
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var expiryDate = isDemo
                ? DateTime.Now.AddDays(7)
                : DateTime.Now.AddMonths(durationMonths);

            var query = @"
                UPDATE [um_v2.1].[dbo].[tbl_um_user] SET
                    user_status = 1,
                    data_entered_date = GETDATE(),
                    expiry_date = @ExpiryDate,
                    demo = @IsDemo,
                    disabled_date = NULL,
                    finalAmount = @Final,
                    paid_amount = @Paid
                WHERE user_id_pk = @UserId";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@UserId", userId);
            cmd.Parameters.AddWithValue("@ExpiryDate", expiryDate);
            cmd.Parameters.AddWithValue("@IsDemo", isDemo);
            cmd.Parameters.AddWithValue("@Final", finalAmount);
            cmd.Parameters.AddWithValue("@Paid", paidAmount);

            var result = await cmd.ExecuteNonQueryAsync() > 0;

            if (result && features.Count > 0)
                await UpdateUserFeaturesAsync(userId, features);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error activating user: {UserId}", userId);
            return false;
        }
    }
    public async Task<bool> RenewUserAsync(int userId, int durationMonths, bool isDemo,
    DateTime baseDate, decimal finalAmount, decimal paidAmount)
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var expiryDate = isDemo ? baseDate.AddDays(7) : baseDate.AddMonths(durationMonths);

            // When converting a demo to a paid plan, data_entered_date must be set —
            // otherwise the account is excluded from "Current" (requires it) and
            // from "UnusedDemos" (requires demo = 1), so it vanishes from the UI.
            const string query = @"
            UPDATE [um_v2.1].[dbo].[tbl_um_user] SET
                user_status = 1,
                expiry_date = @ExpiryDate,
                demo = @IsDemo,
                disabled_date = NULL,
                finalAmount = @Final,
                paid_amount = @Paid,
                data_entered_date = CASE WHEN @IsDemo = 1
                                         THEN data_entered_date
                                         ELSE ISNULL(data_entered_date, GETDATE()) END,
                data_modified_date = GETDATE()
            WHERE user_id_pk = @UserId";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@UserId", userId);
            cmd.Parameters.AddWithValue("@ExpiryDate", expiryDate);
            cmd.Parameters.AddWithValue("@IsDemo", isDemo);
            cmd.Parameters.AddWithValue("@Final", finalAmount);
            cmd.Parameters.AddWithValue("@Paid", paidAmount);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error renewing user: {UserId}", userId);
            return false;
        }
    }
    // ==================== PENDING USERS ====================
    public async Task<(List<PendingUser> Users, int TotalCount)> GetPendingUsersAsync(
        string? search, int page, int pageSize)
    {
        var users = new List<PendingUser>();
        var totalCount = 0;

        try
        {
            using var conn = new SqlConnection(_registrationConnectionString);
            await conn.OpenAsync();

            var searchClause = "";
            if (!string.IsNullOrWhiteSpace(search))
            {
                searchClause = @" WHERE CustomerName LIKE @Search OR Email LIKE @Search
                              OR username LIKE @Search OR CompanyName LIKE @Search
                              OR MobileNumber LIKE @Search";
            }

            var countQuery = $@"SELECT COUNT(*)
                            FROM [LadhaniTaxGuide].[dbo].[registration_online]
                            {searchClause}";

            using (var countCmd = new SqlCommand(countQuery, conn))
            {
                if (!string.IsNullOrWhiteSpace(search))
                    countCmd.Parameters.AddWithValue("@Search", $"%{search}%");

                totalCount = Convert.ToInt32(await countCmd.ExecuteScalarAsync());
            }

            var query = $@"
            SELECT [unique_id], [CustomerName], [username], [Email], [MobileNumber],
                   [CompanyName], [SalespersonName], [date], [itax], [wtax], [stax],
                   [sst], [fed], [customs], [companylaw], [ipLaw], [itrindia],
                   [finalAmount], [duration]
            FROM [LadhaniTaxGuide].[dbo].[registration_online]
            {searchClause}
            ORDER BY [date] DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";

            using var cmd = new SqlCommand(query, conn);
            if (!string.IsNullOrWhiteSpace(search))
                cmd.Parameters.AddWithValue("@Search", $"%{search}%");
            cmd.Parameters.AddWithValue("@Offset", (page - 1) * pageSize);
            cmd.Parameters.AddWithValue("@PageSize", pageSize);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                users.Add(new PendingUser
                {
                    UniqueId = Convert.ToInt32(reader["unique_id"]),
                    CustomerName = reader["CustomerName"]?.ToString(),
                    Username = reader["username"]?.ToString(),
                    Email = reader["Email"]?.ToString(),
                    MobileNumber = reader["MobileNumber"]?.ToString(),
                    CompanyName = reader["CompanyName"]?.ToString(),
                    SalespersonName = reader["SalespersonName"]?.ToString(),
                    Date = reader["date"] as DateTime?,
                    Itax = reader["itax"] != DBNull.Value && Convert.ToBoolean(reader["itax"]),
                    Wtax = reader["wtax"] != DBNull.Value && Convert.ToBoolean(reader["wtax"]),
                    Stax = reader["stax"] != DBNull.Value && Convert.ToBoolean(reader["stax"]),
                    Sst = reader["sst"] != DBNull.Value && Convert.ToBoolean(reader["sst"]),
                    Fed = reader["fed"] != DBNull.Value && Convert.ToBoolean(reader["fed"]),
                    Customs = reader["customs"] != DBNull.Value && Convert.ToBoolean(reader["customs"]),
                    CompanyLaw = reader["companylaw"] != DBNull.Value && Convert.ToBoolean(reader["companylaw"]),
                    IpLaw = reader["ipLaw"] != DBNull.Value && Convert.ToBoolean(reader["ipLaw"]),
                    ItrIndia = reader["itrindia"] != DBNull.Value && Convert.ToBoolean(reader["itrindia"]),
                    FinalAmount = reader["finalAmount"] != DBNull.Value
                        ? Convert.ToDecimal(reader["finalAmount"]) : 0,
                    Duration = reader["duration"] != DBNull.Value
                        ? Convert.ToInt32(reader["duration"]) : 0
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting pending users");
        }

        return (users, totalCount);
    }

    public async Task<PendingUser?> GetPendingUserByIdAsync(int uniqueId)
    {
        try
        {
            using var conn = new SqlConnection(_registrationConnectionString);
            await conn.OpenAsync();

            var query = @"SELECT * FROM [LadhaniTaxGuide].[dbo].[registration_online]
                         WHERE [unique_id] = @UniqueId";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@UniqueId", uniqueId);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new PendingUser
                {
                    UniqueId = Convert.ToInt32(reader["unique_id"]),
                    CustomerName = reader["CustomerName"]?.ToString(),
                    Username = reader["username"]?.ToString(),
                    Email = reader["Email"]?.ToString(),
                    MobileNumber = reader["MobileNumber"]?.ToString(),
                    CompanyName = reader["CompanyName"]?.ToString(),
                    SalespersonName = reader["SalespersonName"]?.ToString(),
                    Date = reader["date"] as DateTime?,
                    Itax = reader["itax"] != DBNull.Value && Convert.ToBoolean(reader["itax"]),
                    Wtax = reader["wtax"] != DBNull.Value && Convert.ToBoolean(reader["wtax"]),
                    Stax = reader["stax"] != DBNull.Value && Convert.ToBoolean(reader["stax"]),
                    Sst = reader["sst"] != DBNull.Value && Convert.ToBoolean(reader["sst"]),
                    Fed = reader["fed"] != DBNull.Value && Convert.ToBoolean(reader["fed"]),
                    Customs = reader["customs"] != DBNull.Value && Convert.ToBoolean(reader["customs"]),
                    CompanyLaw = reader["companylaw"] != DBNull.Value && Convert.ToBoolean(reader["companylaw"]),
                    IpLaw = reader["ipLaw"] != DBNull.Value && Convert.ToBoolean(reader["ipLaw"]),
                    ItrIndia = reader["itrindia"] != DBNull.Value && Convert.ToBoolean(reader["itrindia"]),
                    FinalAmount = reader["finalAmount"] != DBNull.Value
                        ? Convert.ToDecimal(reader["finalAmount"]) : 0,
                    Duration = reader["duration"] != DBNull.Value
                        ? Convert.ToInt32(reader["duration"]) : 0
                };
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting pending user: {UniqueId}", uniqueId);
        }
        return null;
    }

    public async Task<bool> TransferPendingUserAsync(
    int uniqueId,
    decimal paidAmount,
    bool isDemo,
    int? salespersonId = null,
    string accountType = "Paid")
    {
        try
        {
            var pendingUser = await GetPendingUserByIdAsync(uniqueId);
            if (pendingUser == null) return false;

            if (string.IsNullOrWhiteSpace(pendingUser.Username) ||
                pendingUser.Username.Contains(' '))
            {
                _logger.LogWarning("Invalid username for pending user: {UniqueId}", uniqueId);
                return false;
            }

            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            // If a salesperson was selected, use their name and id.
            // Otherwise fall back to the pending user's original text name.
            string? salespersonName = pendingUser.SalespersonName;
            if (salespersonId.HasValue)
            {
                using var nameCmd = new SqlCommand(
                    "SELECT salesperson_name FROM [um_v2.1].[dbo].[tbl_um_salesperson] WHERE salesperson_id_pk = @Id", conn);
                nameCmd.Parameters.AddWithValue("@Id", salespersonId.Value);
                var nameResult = await nameCmd.ExecuteScalarAsync();
                if (nameResult != null && nameResult != DBNull.Value)
                    salespersonName = nameResult.ToString();
            }

            var uniqueUsername = await GetUniqueUsernameAsync(conn, pendingUser.Username);
            accountType = string.IsNullOrWhiteSpace(accountType) ? "Paid" : accountType;
            var duration = pendingUser.Duration;
            var expiryDate = DateTime.Now.AddDays(duration);

            var insertQuery = @"
                INSERT INTO [um_v2.1].[dbo].[tbl_um_user]
                ([first_name], [phone], [email], [user_role], [user_name], [password],
                 [user_status], [data_entered_date], [data_entered_by], [data_modified_date], [data_modified_by],
                 [printlimit], [CompanyName], [SalespersonName], [salesperson_id_fk],
                 [finalAmount], [expiry_date], [demo], [account_type], [paid_amount])
                OUTPUT INSERTED.user_id_pk
                VALUES
                (@FirstName, @Phone, @Email, 'User', @UserName, @Password,
                 1, @DataEnteredDate, 1, GETDATE(), 1,
                 20, @CompanyName, @SalespersonName, @SalespersonId,
                 @FinalAmount, @ExpiryDate, @IsDemo, @AccountType, @PaidAmount)";

            int newUserId;
            using (var cmd = new SqlCommand(insertQuery, conn))
            {
                cmd.Parameters.AddWithValue("@FirstName", (object?)pendingUser.CustomerName ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Phone", (object?)pendingUser.MobileNumber ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Email", (object?)pendingUser.Email ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@UserName", uniqueUsername);
                cmd.Parameters.AddWithValue("@Password", "changeme123");
                cmd.Parameters.AddWithValue("@DataEnteredDate", isDemo ? DBNull.Value : DateTime.Now);
                cmd.Parameters.AddWithValue("@CompanyName", (object?)pendingUser.CompanyName ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@SalespersonName", (object?)salespersonName ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@SalespersonId", (object?)salespersonId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@FinalAmount", pendingUser.FinalAmount);
                cmd.Parameters.AddWithValue("@ExpiryDate", isDemo ? DBNull.Value : expiryDate);
                cmd.Parameters.AddWithValue("@IsDemo", isDemo);
                cmd.Parameters.AddWithValue("@PaidAmount", paidAmount);
                cmd.Parameters.AddWithValue("@AccountType", accountType);

                newUserId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
            }

            await InsertPrivilegesAsync(conn, newUserId, pendingUser);

            using (var regConn = new SqlConnection(_registrationConnectionString))
            {
                await regConn.OpenAsync();
                using var delCmd = new SqlCommand(
                    "DELETE FROM [LadhaniTaxGuide].[dbo].[registration_online] WHERE [unique_id] = @UniqueId", regConn);
                delCmd.Parameters.AddWithValue("@UniqueId", uniqueId);
                await delCmd.ExecuteNonQueryAsync();
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error transferring pending user: {UniqueId}", uniqueId);
            return false;
        }
    }

    private static async Task<string> GetUniqueUsernameAsync(SqlConnection conn, string baseUsername)
    {
        var uniqueUsername = baseUsername;
        var counter = 1;

        while (true)
        {
            using var cmd = new SqlCommand(
                "SELECT COUNT(*) FROM [um_v2.1].[dbo].[tbl_um_user] WHERE user_name = @UserName", conn);
            cmd.Parameters.AddWithValue("@UserName", uniqueUsername);
            var count = Convert.ToInt32(await cmd.ExecuteScalarAsync());

            if (count == 0) break;

            uniqueUsername = $"{baseUsername}{counter}";
            counter++;
        }

        return uniqueUsername;
    }

    private async Task InsertPrivilegesAsync(SqlConnection conn, int userId, PendingUser pendingUser)
    {
        var modules = await GetModulesAsync();
        if (modules.Count == 0) return;

        var staticColumns = new[] { "user_id_fk", "form_id_fk", "add_permission", "delete_permission", "modify_permission", "read_permission" };
        var privilegeColumns = modules.Where(m => !string.IsNullOrEmpty(m.PrivilegeColumn))
                                     .Select(m => m.PrivilegeColumn).ToList();

        var allColumns = staticColumns.Concat(privilegeColumns).ToList();
        var paramNames = allColumns.Select(c => $"@{c}").ToList();

        var query = $"INSERT INTO [um_v2.1].[dbo].[tbl_um_privilege] ({string.Join(", ", allColumns)}) " +
                    $"VALUES ({string.Join(", ", paramNames)})";

        using var cmd = new SqlCommand(query, conn);
        cmd.Parameters.AddWithValue("@user_id_fk", userId);
        cmd.Parameters.AddWithValue("@form_id_fk", 8);
        cmd.Parameters.AddWithValue("@add_permission", 1);
        cmd.Parameters.AddWithValue("@delete_permission", 1);
        cmd.Parameters.AddWithValue("@modify_permission", 1);
        cmd.Parameters.AddWithValue("@read_permission", 1);

        foreach (var module in modules)
        {
            if (string.IsNullOrEmpty(module.PrivilegeColumn)) continue;

            var value = module.RegistrationOnlineColumn switch
            {
                "itax" => pendingUser.Itax ? 1 : 0,
                "wtax" => pendingUser.Wtax ? 1 : 0,
                "stax" => pendingUser.Stax ? 1 : 0,
                "sst" => pendingUser.Sst ? 1 : 0,
                "fed" => pendingUser.Fed ? 1 : 0,
                "customs" => pendingUser.Customs ? 1 : 0,
                "companylaw" => pendingUser.CompanyLaw ? 1 : 0,
                "ipLaw" => pendingUser.IpLaw ? 1 : 0,
                "itrindia" => pendingUser.ItrIndia ? 1 : 0,
                _ => 0
            };

            cmd.Parameters.AddWithValue($"@{module.PrivilegeColumn}", value);
        }

        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<bool> DeletePendingUserAsync(int uniqueId)
    {
        try
        {
            using var conn = new SqlConnection(_registrationConnectionString);
            await conn.OpenAsync();

            using var cmd = new SqlCommand(
                "DELETE FROM [LadhaniTaxGuide].[dbo].[registration_online] WHERE [unique_id] = @UniqueId", conn);
            cmd.Parameters.AddWithValue("@UniqueId", uniqueId);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting pending user: {UniqueId}", uniqueId);
            return false;
        }
    }

    // ==================== HISTORY ====================
    public async Task<List<PasswordResetLog>> GetPasswordResetHistoryAsync(int userId)
    {
        var logs = new List<PasswordResetLog>();
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var query = @"
                SELECT TOP 1000 id, user_id_fk, email, reset_code, created_at,
                       verified_at, failed_attempts, ip_address, status
                FROM [um_v2.1].[dbo].[tbl_um_password_reset_log]
                WHERE user_id_fk = @UserId
                ORDER BY created_at DESC";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@UserId", userId);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                logs.Add(new PasswordResetLog
                {
                    Id = Convert.ToInt32(reader["id"]),
                    UserId = Convert.ToInt32(reader["user_id_fk"]),
                    Email = reader["email"]?.ToString() ?? "",
                    ResetCode = reader["reset_code"]?.ToString() ?? "",
                    CreatedAt = reader["created_at"] as DateTime?,
                    VerifiedAt = reader["verified_at"] as DateTime?,
                    FailedAttempts = reader["failed_attempts"] != DBNull.Value
                        ? Convert.ToInt32(reader["failed_attempts"]) : 0,
                    IpAddress = reader["ip_address"]?.ToString(),
                    Status = reader["status"]?.ToString()
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting password reset history: {UserId}", userId);
        }
        return logs;
    }

    public async Task<List<LoginHistory>> GetLoginHistoryAsync(int userId)
    {
        var logs = new List<LoginHistory>();
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var query = @"
                SELECT TOP 1000 session_id, login_time, logout_time, is_active,
                       ip_address, user_agent, session_pk
                FROM [um_v2.1].[dbo].[tbl_um_user_session]
                WHERE user_id_pk = @UserId
                ORDER BY login_time DESC";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@UserId", userId);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                logs.Add(new LoginHistory
                {
                    SessionId = reader["session_id"]?.ToString() ?? "",
                    LoginTime = reader["login_time"] as DateTime?,
                    LogoutTime = reader["logout_time"] as DateTime?,
                    IsActive = reader["is_active"] != DBNull.Value
                        && Convert.ToBoolean(reader["is_active"]),
                    IpAddress = reader["ip_address"]?.ToString(),
                    UserAgent = reader["user_agent"]?.ToString(),
                    SessionPk = Convert.ToInt32(reader["session_pk"])
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting login history: {UserId}", userId);
        }
        return logs;
    }

    public async Task<List<PrintLog>> GetPrintLogAsync(int userId)
    {
        var logs = new List<PrintLog>();
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            const string query = @"
                SELECT TOP 1000 log_id, user_id, user_name, print_date, s_no
                FROM [um_v2.1].[dbo].[printlog]
                WHERE user_id = @UserId
                ORDER BY print_date DESC";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@UserId", userId);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                logs.Add(new PrintLog
                {
                    LogId = Convert.ToInt32(reader["log_id"]),
                    UserId = reader["user_id"] != DBNull.Value
                        ? Convert.ToInt32(reader["user_id"]) : null,
                    UserName = reader["user_name"]?.ToString(),
                    PrintDate = reader["print_date"] as DateTime?,
                    SNo = reader["s_no"] != DBNull.Value
                        ? Convert.ToInt32(reader["s_no"]) : null
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting print log: {UserId}", userId);
        }
        return logs;
    }

    public async Task<List<User>> GetExpiringSoonAsync(int? salespersonId = null, int days = 7)
    {
        var users = new List<User>();
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var scopeClause = salespersonId.HasValue
                ? " AND u.[salesperson_id_fk] = @SalespersonId"
                : "";

            var query = $@"
                SELECT
                    u.[user_id_pk], u.[first_name], u.[user_name], u.[email], u.[phone],
                    u.[CompanyName], u.[SalespersonName], u.[salesperson_id_fk],
                    u.[data_entered_date], u.[expiry_date], u.[disabled_date],
                    u.[user_status], u.[demo], u.[account_type], u.[finalAmount], u.[paid_amount],
                    ISNULL(p.[read_incometax], 0) AS read_incometax,
                    ISNULL(p.[read_wht], 0) AS read_wht,
                    ISNULL(p.[read_stax], 0) AS read_stax,
                    ISNULL(p.[read_sst], 0) AS read_sst,
                    ISNULL(p.[read_fed], 0) AS read_fed,
                    ISNULL(p.[read_customs], 0) AS read_customs,
                    ISNULL(p.[read_company], 0) AS read_company,
                    ISNULL(p.[read_intellectual], 0) AS read_intellectual,
                    ISNULL(p.[read_itr], 0) AS read_itr
                FROM [um_v2.1].[dbo].[tbl_um_user] u
                LEFT JOIN [um_v2.1].[dbo].[tbl_um_privilege] p
                    ON u.[user_id_pk] = p.[user_id_fk]
                WHERE u.[user_status] = 1
                  AND u.[demo] = 0
                  AND u.[expiry_date] IS NOT NULL
                  AND DATEDIFF(DAY, CAST(GETDATE() AS DATE), CAST(u.[expiry_date] AS DATE))
                        BETWEEN 0 AND @Days
                  {scopeClause}
                ORDER BY u.[expiry_date] ASC";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Days", days);
            if (salespersonId.HasValue)
                cmd.Parameters.AddWithValue("@SalespersonId", salespersonId.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                users.Add(MapUser(reader));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting expiring-soon users");
        }
        return users;
    }

    public async Task<int> GetExpiringSoonCountAsync(int? salespersonId = null, int days = 7)
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var scopeClause = salespersonId.HasValue
                ? " AND u.[salesperson_id_fk] = @SalespersonId"
                : "";

            var query = $@"
            SELECT COUNT(*)
            FROM [um_v2.1].[dbo].[tbl_um_user] u
            WHERE u.[user_status] = 1
              AND u.[demo] = 0
              AND u.[expiry_date] IS NOT NULL
              AND DATEDIFF(DAY, CAST(GETDATE() AS DATE), CAST(u.[expiry_date] AS DATE)) BETWEEN 0 AND @Days
              {scopeClause}";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Days", days);
            if (salespersonId.HasValue)
                cmd.Parameters.AddWithValue("@SalespersonId", salespersonId.Value);

            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting expiring-soon count");
            return 0;
        }
    }

    // ==================== SALESPERSON ADMIN ====================

    public async Task<List<Salesperson>> GetAllSalespersonsAsync()
    {
        var list = new List<Salesperson>();
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            const string query = @"
                SELECT salesperson_id_pk, salesperson_name, login_username, role, is_active
                FROM [um_v2.1].[dbo].[tbl_um_salesperson]
                WHERE role = 'Salesperson'
                ORDER BY salesperson_name";

            using var cmd = new SqlCommand(query, conn);
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new Salesperson
                {
                    Id = Convert.ToInt32(reader["salesperson_id_pk"]),
                    Name = reader["salesperson_name"]?.ToString() ?? "",
                    Username = reader["login_username"]?.ToString() ?? "",
                    Role = reader["role"]?.ToString() ?? "Salesperson",
                    IsActive = reader["is_active"] != DBNull.Value
                        && Convert.ToBoolean(reader["is_active"])
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all salespersons");
        }
        return list;
    }

    public async Task<bool> CreateSalespersonAsync(string name, string username, string password)
    {
        try
        {
            var hash = BCrypt.Net.BCrypt.HashPassword(password);

            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            const string query = @"
            INSERT INTO [um_v2.1].[dbo].[tbl_um_salesperson]
                (salesperson_name, login_username, password_hash, role, is_active)
            VALUES
                (@Name, @Username, @Hash, 'Salesperson', 1)";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Name", name);
            cmd.Parameters.AddWithValue("@Username", username);
            cmd.Parameters.AddWithValue("@Hash", hash);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating salesperson: {Username}", username);
            return false;
        }
    }

    public async Task<bool> UpdateSalespersonPasswordAsync(int salespersonId, string newPassword)
    {
        try
        {
            var hash = BCrypt.Net.BCrypt.HashPassword(newPassword);

            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            const string query = @"
                UPDATE [um_v2.1].[dbo].[tbl_um_salesperson]
                SET password_hash = @Hash
                WHERE salesperson_id_pk = @Id AND role = 'Salesperson'";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Hash", hash);
            cmd.Parameters.AddWithValue("@Id", salespersonId);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating salesperson password: {Id}", salespersonId);
            return false;
        }
    }

    public async Task<bool> UpdateSalespersonStatusAsync(int salespersonId, bool isActive)
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            const string query = @"
                UPDATE [um_v2.1].[dbo].[tbl_um_salesperson]
                SET is_active = @Active
                WHERE salesperson_id_pk = @Id AND role = 'Salesperson'";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Active", isActive);
            cmd.Parameters.AddWithValue("@Id", salespersonId);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating salesperson status: {Id}", salespersonId);
            return false;
        }
    }

    // ==================== ONLINE USERS ====================

    public async Task<List<OnlineUser>> GetOnlineUsersAsync(int? salespersonId = null)
    {
        var list = new List<OnlineUser>();
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var scopeClause = salespersonId.HasValue
                ? " AND u.[salesperson_id_fk] = @SalespersonId"
                : "";

            var query = $@"
                SELECT s.[session_pk], s.[session_id], s.[user_id_pk], s.[login_time],
                       s.[ip_address], s.[user_agent],
                       u.[first_name], u.[user_name], u.[email], u.[SalespersonName]
                FROM [um_v2.1].[dbo].[tbl_um_user_session] s
                INNER JOIN [um_v2.1].[dbo].[tbl_um_user] u
                    ON s.[user_id_pk] = u.[user_id_pk]
                WHERE s.[is_active] = 1
                  AND s.[logout_time] IS NULL{scopeClause}
                ORDER BY s.[login_time] DESC";

            using var cmd = new SqlCommand(query, conn);
            if (salespersonId.HasValue)
                cmd.Parameters.AddWithValue("@SalespersonId", salespersonId.Value);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new OnlineUser
                {
                    SessionPk = Convert.ToInt32(reader["session_pk"]),
                    SessionId = reader["session_id"]?.ToString() ?? "",
                    UserId = Convert.ToInt32(reader["user_id_pk"]),
                    LoginTime = reader["login_time"] as DateTime?,
                    IpAddress = reader["ip_address"]?.ToString(),
                    UserAgent = reader["user_agent"]?.ToString(),
                    FirstName = reader["first_name"]?.ToString() ?? "",
                    UserName = reader["user_name"]?.ToString() ?? "",
                    Email = reader["email"]?.ToString() ?? "",
                    SalespersonName = reader["SalespersonName"]?.ToString()
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting online users");
        }
        return list;
    }

    public async Task ExpireOverdueAccountsAsync()
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var expireQuery = @"
                UPDATE [um_v2.1].[dbo].[tbl_um_user]
                SET user_status = 0,
                    disabled_date = ISNULL(disabled_date, expiry_date)
                WHERE user_status = 1
                  AND expiry_date IS NOT NULL
                  AND expiry_date < GETDATE()";

            using (var cmd = new SqlCommand(expireQuery, conn))
            {
                await cmd.ExecuteNonQueryAsync();
            }

            var sessionQuery = @"
                UPDATE s
                SET s.logout_time = ISNULL(s.logout_time, GETDATE()),
                    s.is_active = 0
                FROM [um_v2.1].[dbo].[tbl_um_user_session] s
                INNER JOIN [um_v2.1].[dbo].[tbl_um_user] u
                    ON s.user_id_pk = u.user_id_pk
                WHERE u.user_status = 0
                  AND (s.logout_time IS NULL OR s.is_active = 1)";

            using (var cmd = new SqlCommand(sessionQuery, conn))
            {
                await cmd.ExecuteNonQueryAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error expiring overdue accounts");
        }
    }
}