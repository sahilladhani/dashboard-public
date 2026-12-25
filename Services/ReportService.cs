using LTGDashboard.Models;
using Microsoft.Data.SqlClient;

namespace LTGDashboard.Services;

public interface IReportService
{
    Task<List<ProblemReport>> GetReportsAsync(
        string? status = null, int? userId = null, int page = 1, int pageSize = 25);

    Task<int> GetReportCountAsync(string? status = null, int? userId = null);
    Task<ProblemReport?> GetReportByIdAsync(int reportId);
    Task<List<ProblemReply>> GetRepliesAsync(int reportId);

    Task<bool> AddReplyAsync(int reportId, int? adminId, string replyText, bool isAdminReply);
    Task<bool> UpdateReportStatusAsync(int reportId, string status);

    Task<int> GetPendingReportCountAsync();
    Task<List<ProblemReport>> GetPendingReportsAsync(int limit = 5);

    Task<int?> GetStaffIdByUsernameAsync(string username);
}

public class ReportService : IReportService
{
    private readonly string _mainConnectionString;
    private readonly ILogger<ReportService> _logger;

    public ReportService(IConfiguration configuration, ILogger<ReportService> logger)
    {
        _mainConnectionString = configuration.GetConnectionString("MainDb")
            ?? throw new InvalidOperationException("MainDb connection string not configured");
        _logger = logger;
    }

    public async Task<List<ProblemReport>> GetReportsAsync(
        string? status = null, int? userId = null, int page = 1, int pageSize = 25)
    {
        var list = new List<ProblemReport>();

        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var where = new List<string>();
            if (!string.IsNullOrWhiteSpace(status)) where.Add("r.status = @Status");
            if (userId.HasValue) where.Add("r.user_id = @UserId");

            var whereClause = where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : "";

            var query = $@"
                SELECT r.report_id, r.user_id, r.category, r.subject, r.description,
                       r.status, r.created_date, r.updated_date,
                       u.first_name, u.email,
                       (SELECT COUNT(*) FROM [um_v2.1].[dbo].[tbl_problem_replies] pr
                        WHERE pr.report_id = r.report_id) AS reply_count
                FROM [um_v2.1].[dbo].[tbl_problem_reports] r
                LEFT JOIN [um_v2.1].[dbo].[tbl_um_user] u ON r.user_id = u.user_id_pk
                {whereClause}
                ORDER BY r.created_date DESC
                OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";

            using var cmd = new SqlCommand(query, conn);
            if (!string.IsNullOrWhiteSpace(status))
                cmd.Parameters.AddWithValue("@Status", status);
            if (userId.HasValue)
                cmd.Parameters.AddWithValue("@UserId", userId.Value);

            cmd.Parameters.AddWithValue("@Offset", (page - 1) * pageSize);
            cmd.Parameters.AddWithValue("@PageSize", pageSize);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(MapReport(reader));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting problem reports");
        }

        return list;
    }

    public async Task<int> GetReportCountAsync(string? status = null, int? userId = null)
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            var where = new List<string>();
            if (!string.IsNullOrWhiteSpace(status)) where.Add("status = @Status");
            if (userId.HasValue) where.Add("user_id = @UserId");

            var whereClause = where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : "";
            var query = $"SELECT COUNT(*) FROM [um_v2.1].[dbo].[tbl_problem_reports] {whereClause}";

            using var cmd = new SqlCommand(query, conn);
            if (!string.IsNullOrWhiteSpace(status))
                cmd.Parameters.AddWithValue("@Status", status);
            if (userId.HasValue)
                cmd.Parameters.AddWithValue("@UserId", userId.Value);

            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting report count");
            return 0;
        }
    }

    public async Task<ProblemReport?> GetReportByIdAsync(int reportId)
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            const string query = @"
                SELECT r.report_id, r.user_id, r.category, r.subject, r.description,
                       r.status, r.created_date, r.updated_date,
                       u.first_name, u.email,
                       (SELECT COUNT(*) FROM [um_v2.1].[dbo].[tbl_problem_replies] pr
                        WHERE pr.report_id = r.report_id) AS reply_count
                FROM [um_v2.1].[dbo].[tbl_problem_reports] r
                LEFT JOIN [um_v2.1].[dbo].[tbl_um_user] u ON r.user_id = u.user_id_pk
                WHERE r.report_id = @Id";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Id", reportId);

            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
                return MapReport(reader);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting report: {ReportId}", reportId);
        }

        return null;
    }

    public async Task<List<ProblemReply>> GetRepliesAsync(int reportId)
    {
        var list = new List<ProblemReply>();

        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            const string query = @"
                SELECT r.reply_id, r.report_id, r.admin_id, r.reply_text,
                       r.is_admin_reply, r.created_date,
                       s.salesperson_name AS admin_name
                FROM [um_v2.1].[dbo].[tbl_problem_replies] r
                LEFT JOIN [um_v2.1].[dbo].[tbl_um_salesperson] s
                    ON r.admin_id = s.salesperson_id_pk
                WHERE r.report_id = @Id
                ORDER BY r.created_date ASC";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Id", reportId);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new ProblemReply
                {
                    ReplyId = Convert.ToInt32(reader["reply_id"]),
                    ReportId = Convert.ToInt32(reader["report_id"]),
                    AdminId = reader["admin_id"] != DBNull.Value
                        ? Convert.ToInt32(reader["admin_id"]) : null,
                    ReplyText = reader["reply_text"]?.ToString() ?? "",
                    IsAdminReply = reader["is_admin_reply"] != DBNull.Value
                        && Convert.ToBoolean(reader["is_admin_reply"]),
                    CreatedDate = reader["created_date"] as DateTime?,
                    AdminName = reader["admin_name"]?.ToString()
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting replies: {ReportId}", reportId);
        }

        return list;
    }

    public async Task<bool> AddReplyAsync(
        int reportId, int? adminId, string replyText, bool isAdminReply)
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            const string sql = @"
                INSERT INTO [um_v2.1].[dbo].[tbl_problem_replies]
                    (report_id, admin_id, reply_text, is_admin_reply)
                VALUES (@ReportId, @AdminId, @ReplyText, @IsAdminReply);

                UPDATE [um_v2.1].[dbo].[tbl_problem_reports]
                SET updated_date = GETDATE()
                WHERE report_id = @ReportId;";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@ReportId", reportId);
            cmd.Parameters.AddWithValue("@AdminId", (object?)adminId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@ReplyText", replyText);
            cmd.Parameters.AddWithValue("@IsAdminReply", isAdminReply);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding reply: {ReportId}", reportId);
            return false;
        }
    }

    public async Task<bool> UpdateReportStatusAsync(int reportId, string status)
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            const string query = @"
                UPDATE [um_v2.1].[dbo].[tbl_problem_reports]
                SET status = @Status, updated_date = GETDATE()
                WHERE report_id = @Id";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Status", status);
            cmd.Parameters.AddWithValue("@Id", reportId);

            return await cmd.ExecuteNonQueryAsync() > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating report status: {ReportId}", reportId);
            return false;
        }
    }

    public async Task<int> GetPendingReportCountAsync()
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            using var cmd = new SqlCommand(
                "SELECT COUNT(*) FROM [um_v2.1].[dbo].[tbl_problem_reports] WHERE status = 'Pending'",
                conn);

            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting pending report count");
            return 0;
        }
    }

    public async Task<List<ProblemReport>> GetPendingReportsAsync(int limit = 5)
    {
        var list = new List<ProblemReport>();

        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            const string query = @"
                SELECT TOP (@Limit) r.report_id, r.user_id, r.category, r.subject,
                       r.description, r.status, r.created_date, r.updated_date,
                       u.first_name, u.email,
                       (SELECT COUNT(*) FROM [um_v2.1].[dbo].[tbl_problem_replies] pr
                        WHERE pr.report_id = r.report_id) AS reply_count
                FROM [um_v2.1].[dbo].[tbl_problem_reports] r
                LEFT JOIN [um_v2.1].[dbo].[tbl_um_user] u ON r.user_id = u.user_id_pk
                WHERE r.status = 'Pending'
                ORDER BY r.created_date DESC";

            using var cmd = new SqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@Limit", limit);

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                list.Add(MapReport(reader));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting pending reports");
        }

        return list;
    }

    public async Task<int?> GetStaffIdByUsernameAsync(string username)
    {
        try
        {
            using var conn = new SqlConnection(_mainConnectionString);
            await conn.OpenAsync();

            using var cmd = new SqlCommand(
                "SELECT salesperson_id_pk FROM [um_v2.1].[dbo].[tbl_um_salesperson] WHERE login_username = @Username",
                conn);
            cmd.Parameters.AddWithValue("@Username", username);

            var result = await cmd.ExecuteScalarAsync();
            return result != null && result != DBNull.Value
                ? Convert.ToInt32(result) : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resolving staff id for {Username}", username);
            return null;
        }
    }

    private static ProblemReport MapReport(SqlDataReader reader)
    {
        return new ProblemReport
        {
            ReportId = Convert.ToInt32(reader["report_id"]),
            UserId = Convert.ToInt32(reader["user_id"]),
            Category = reader["category"]?.ToString() ?? "",
            Subject = reader["subject"]?.ToString() ?? "",
            Description = reader["description"]?.ToString() ?? "",
            Status = reader["status"]?.ToString() ?? "Pending",
            CreatedDate = reader["created_date"] as DateTime?,
            UpdatedDate = reader["updated_date"] as DateTime?,
            UserName = reader["first_name"]?.ToString(),
            UserEmail = reader["email"]?.ToString(),
            ReplyCount = reader["reply_count"] != DBNull.Value
                ? Convert.ToInt32(reader["reply_count"]) : 0
        };
    }
}