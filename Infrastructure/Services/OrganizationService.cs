using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using System.Data;

namespace Infrastructure.Services;

public sealed record DirectoryEmployee(int EmpCode, string FullNameAr, int? DepartmentId, string? Email = null);
public sealed record DirectoryDepartment(int DeptId, string DeptName);
public sealed record Directoryempdetailbycode(
    int DeptId,
    string DeptName,
    int? ManagerId,
    string ManagerName,
    int EmpCode,
    string FullNameAr,
    string? Email = null,
    string? Phone = null);
public interface IOrganizationDirectoryService
{
    Task<IReadOnlyList<DirectoryEmployee>> GetActiveEmployeesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<DirectoryDepartment>> GetActiveDepartmentsAsync(CancellationToken ct = default);
    Task<DirectoryDepartment?> GetDepartmentByEmployeeCodeAsync(int empCode, CancellationToken ct = default);


    Task<Directoryempdetailbycode?> GetEmployeedetailsbyCodeAsync(int empCode, CancellationToken ct = default);
}

public sealed class SqlOrganizationDirectoryService(IConfiguration configuration) : IOrganizationDirectoryService
{
    private readonly string _connectionString =
        configuration.GetConnectionString("aradositeConnection")
        ?? configuration["aradositeConnection"]
        ?? throw new InvalidOperationException("Connection string 'aradositeConnection' was not found.");

    public async Task<IReadOnlyList<DirectoryEmployee>> GetActiveEmployeesAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT EMPCODE, FULLNAME, DeptID, Email
            FROM dbo.IntranetEmployees
            WHERE LTRIM(RTRIM(ISNULL(Active, ''))) IN ('Y', '1')
            ORDER BY FULLNAME;
            """;

        var result = new List<DirectoryEmployee>();

        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand(sql, conn) { CommandType = CommandType.Text, CommandTimeout = 30 };

        await conn.OpenAsync(ct);
        await using var reader = await cmd.ExecuteReaderAsync(ct);

        var empCodeOrd = reader.GetOrdinal("EMPCODE");
        var fullNameOrd = reader.GetOrdinal("FULLNAME");
        var deptIdOrd = reader.GetOrdinal("DeptID");
        var emailOrd = reader.GetOrdinal("Email");

        while (await reader.ReadAsync(ct))
        {
            result.Add(new DirectoryEmployee(
                EmpCode: Convert.ToInt32(reader.GetValue(empCodeOrd)),
                FullNameAr: reader.IsDBNull(fullNameOrd) ? string.Empty : reader.GetString(fullNameOrd).Trim(),
                DepartmentId: reader.IsDBNull(deptIdOrd) ? null : Convert.ToInt32(reader.GetValue(deptIdOrd)),
                Email: reader.IsDBNull(emailOrd) ? null : reader.GetString(emailOrd).Trim()));
        }

        return result;
    }

    public async Task<IReadOnlyList<DirectoryDepartment>> GetActiveDepartmentsAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT DeptID, DeptNameConf
            FROM dbo.IntranetDepts
            WHERE LTRIM(RTRIM(ISNULL(Active, ''))) IN ('Y', '1', 'True', 'true')
            ORDER BY DeptNameConf;
            """;

        var items = new List<DirectoryDepartment>();

        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand(sql, conn) { CommandType = CommandType.Text, CommandTimeout = 30 };

        await conn.OpenAsync(ct);
        await using var reader = await cmd.ExecuteReaderAsync(ct);

        var deptIdOrd = reader.GetOrdinal("DeptID");
        var deptNameOrd = reader.GetOrdinal("DeptNameConf");

        while (await reader.ReadAsync(ct))
        {
            var deptName = reader.IsDBNull(deptNameOrd) ? string.Empty : reader.GetString(deptNameOrd).Trim();
            if (!string.IsNullOrWhiteSpace(deptName))
            {
                items.Add(new DirectoryDepartment(
                    DeptId: Convert.ToInt32(reader.GetValue(deptIdOrd)),
                    DeptName: deptName));
            }
        }

        return items
            .GroupBy(d => d.DeptId)
            .Select(g => g.First())
            .OrderBy(d => d.DeptName)
            .ToList();
    }


    public async Task<DirectoryDepartment?> GetDepartmentByEmployeeCodeAsync(int empCode, CancellationToken ct = default)
    {
        if (empCode <= 0)
            return null;

        const string sql = """
        SELECT TOP 1 d.DeptID, d.DeptNameConf
        FROM dbo.IntranetEmployees e
        INNER JOIN dbo.IntranetDepts d ON d.DeptID = e.DeptID
        WHERE e.EMPCODE = @EmpCode
          AND LTRIM(RTRIM(ISNULL(e.Active, ''))) IN ('Y', '1')
          AND LTRIM(RTRIM(ISNULL(d.Active, ''))) IN ('Y', '1', 'True', 'true');
        """;

        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand(sql, conn) { CommandType = CommandType.Text, CommandTimeout = 30 };
        cmd.Parameters.Add("@EmpCode", SqlDbType.Int).Value = empCode;

        await conn.OpenAsync(ct);
        await using var reader = await cmd.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct))
            return null;

        var deptIdOrd = reader.GetOrdinal("DeptID");
        var deptNameOrd = reader.GetOrdinal("DeptNameConf");

        if (reader.IsDBNull(deptIdOrd))
            return null;

        var deptName = reader.IsDBNull(deptNameOrd) ? string.Empty : reader.GetString(deptNameOrd).Trim();
        return new DirectoryDepartment(
            DeptId: Convert.ToInt32(reader.GetValue(deptIdOrd)),
            DeptName: deptName);
    }


    public async Task<Directoryempdetailbycode?> GetEmployeedetailsbyCodeAsync(int empCode, CancellationToken ct = default)
    {
        if (empCode <= 0)
            return null;

        const string sql = """
        SELECT TOP 1
            d.DeptID,
            d.DeptNameConf,
            e.FULLNAME,
            d.ManagerID,
            m.FULLNAME AS ManagerName,
            e.Email,
            e.MobilePhone
        FROM dbo.IntranetEmployees e
        INNER JOIN dbo.IntranetDepts d
            ON d.DeptID = e.DeptID
        LEFT JOIN dbo.IntranetEmployees m
            ON m.EMPCODE = d.ManagerID
        WHERE e.EMPCODE = @EmpCode
          AND LTRIM(RTRIM(ISNULL(e.Active, ''))) IN ('Y', '1')
          AND LTRIM(RTRIM(ISNULL(d.Active, ''))) IN ('Y', '1', 'True', 'true');
        """;

        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand(sql, conn)
        {
            CommandType = CommandType.Text,
            CommandTimeout = 30
        };
        cmd.Parameters.Add("@EmpCode", SqlDbType.Int).Value = empCode;

        await conn.OpenAsync(ct);
        await using var reader = await cmd.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct))
            return null;

        var deptIdOrd = reader.GetOrdinal("DeptID");
        if (reader.IsDBNull(deptIdOrd))
            return null;

        var deptNameOrd = reader.GetOrdinal("DeptNameConf");
        var fullNameOrd = reader.GetOrdinal("FULLNAME");
        var managerIdOrd = reader.GetOrdinal("ManagerID");
        var managerNameOrd = reader.GetOrdinal("ManagerName");
        var emailOrd = reader.GetOrdinal("Email");
        var mobilePhoneOrd = reader.GetOrdinal("MobilePhone");

        var deptId = Convert.ToInt32(reader.GetValue(deptIdOrd));
        var deptName = reader.IsDBNull(deptNameOrd) ? string.Empty : reader.GetString(deptNameOrd).Trim();
        var fullName = reader.IsDBNull(fullNameOrd) ? string.Empty : reader.GetString(fullNameOrd).Trim();
        int? managerId = reader.IsDBNull(managerIdOrd) ? null : Convert.ToInt32(reader.GetValue(managerIdOrd));
        var managerName = reader.IsDBNull(managerNameOrd) ? string.Empty : reader.GetString(managerNameOrd).Trim();
        var email = reader.IsDBNull(emailOrd) ? string.Empty : reader.GetString(emailOrd).Trim();
        var mobilePhone = reader.IsDBNull(mobilePhoneOrd) ? string.Empty : reader.GetString(mobilePhoneOrd).Trim();

        return new Directoryempdetailbycode(
         DeptId: deptId,
         DeptName: deptName,
         ManagerId: managerId,
         ManagerName: managerName,
         EmpCode: empCode,
         FullNameAr: fullName,
         Email: string.IsNullOrWhiteSpace(email) ? null : email,
         Phone: string.IsNullOrWhiteSpace(mobilePhone) ? null : mobilePhone
     );

    }
}