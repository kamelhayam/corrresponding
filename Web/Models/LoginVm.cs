using System.ComponentModel.DataAnnotations;

namespace Web.Models;

public class LoginVm
{
    [Required(ErrorMessage = "اسم المستخدم مطلوب.")]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "كلمة المرور مطلوبة.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}