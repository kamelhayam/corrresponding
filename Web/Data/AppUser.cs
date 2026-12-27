using Microsoft.AspNetCore.Identity;

namespace Web.Data;

public class AppUser : IdentityUser
{
    public int EmpCode { get; set; }
    public int? DepartmentId { get; set; }
    public string FullNameAr { get; set; } = string.Empty;
}

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Registrar = "Registrar";
    public const string Employee = "Employee";
    public const string Director = "Director";

    public static readonly string[] All = { Admin, Registrar, Employee, Director };
}