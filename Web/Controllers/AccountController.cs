using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Web.Data;
using Web.Models;

namespace Web.Controllers;

[AllowAnonymous]
public class AccountController : Controller
{
    private readonly UserManager<AppUser> _userManager;
    private readonly SignInManager<AppUser> _signInManager;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        UserManager<AppUser> userManager,
        SignInManager<AppUser> signInManager,
        ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
        => View(new LoginVm { ReturnUrl = returnUrl });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginVm vm)
    {
        if (!ModelState.IsValid)
            return View(vm);

        var loginInput = (vm.UserName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(loginInput))
        {
            ModelState.AddModelError(nameof(vm.UserName), "يرجى إدخال اسم المستخدم أو البريد الإلكتروني.");
            vm.Password = string.Empty;
            return View(vm);
        }

        // البحث بالـ UserName (أو EmpCode المخزّن كـ UserName) ثم بالـ Email
        var user = await _userManager.FindByNameAsync(loginInput);
        if (user is null && loginInput.Contains('@'))
        {
            user = await _userManager.FindByEmailAsync(loginInput);
        }

        if (user is null)
        {
            _logger.LogWarning("Failed sign-in: user not found for {Input}.", loginInput);
            ModelState.AddModelError(string.Empty, "اسم المستخدم أو كلمة المرور غير صحيحة.");
            vm.Password = string.Empty;
            return View(vm);
        }

        if (user is null && int.TryParse(loginInput, out var empCodeInput) && empCodeInput > 0)
        {
            user = await _userManager.Users.FirstOrDefaultAsync(u => u.EmpCode == empCodeInput);
        }


        var result = await _signInManager.PasswordSignInAsync(
            user, vm.Password, vm.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            _logger.LogInformation("User {UserId} ({UserName}) signed in.", user.Id, user.UserName);
            return !string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl)
                ? LocalRedirect(vm.ReturnUrl)
                : RedirectToAction("Index", "Home");
        }

        if (result.IsNotAllowed)
        {
            ModelState.AddModelError(string.Empty, "الحساب غير مفعّل لتسجيل الدخول.");
        }
        else if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "تم إيقاف الحساب مؤقتاً بسبب محاولات متكررة. حاول لاحقاً.");
        }
        else
        {
            ModelState.AddModelError(string.Empty, "اسم المستخدم أو كلمة المرور غير صحيحة.");
        }

        _logger.LogWarning("Failed sign-in for {User}. LockedOut={Locked}, NotAllowed={NotAllowed}",
            user.UserName, result.IsLockedOut, result.IsNotAllowed);

        vm.Password = string.Empty;
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            await _signInManager.SignOutAsync();
            TempData["LoggedOut"] = true;
        }

        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();
}