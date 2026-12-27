using Domain.Enums;


namespace Domain.Entities;
public sealed record EmployeesDropdownItem(int EmpCode, string FullNameAr, int? DepartmentId);
public sealed record DepartmentsDropdownItem(int DeptId, string DeptName);

public sealed class UserFunctionPermission
{
    public int Id { get; set; }
    public int EmpCode { get; set; }
    public string FunctionKey { get; set; } = string.Empty;
    public int GrantedByEmpCode { get; set; }
    public DateTime GrantedAtUtc { get; set; } = DateTime.UtcNow;
}
public sealed record PermissionAuditSummary(int GrantedByEmpCode, DateTime GrantedAtUtc, int TotalCount);

public sealed class ManageUserFunctionsVm
{
    public int SelectedEmpCode { get; set; }
    public List<string> SelectedFunctions { get; set; } = [];
    public List<EmployeesDropdownItem> Employees { get; set; } = [];
    public PermissionAuditSummary? AuditSummary { get; set; }
}