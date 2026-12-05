using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PharmaStock.MVC.Data;
using PharmaStock.MVC.Models.Entities;
using PharmaStock.MVC.Models.ViewModels;
using PharmaStock.Shared.Constants;

namespace PharmaStock.MVC.Controllers;

public sealed class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly PharmaStockDbContext _db;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        RoleManager<IdentityRole> roleManager,
        PharmaStockDbContext db)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _roleManager = roleManager;
        _db = db;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Login(string? returnUrl = null)
    {
        ViewBag.DbConnected = await CanConnectSafelyAsync();
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!await CanConnectSafelyAsync())
        {
            ModelState.AddModelError(string.Empty,
                "MySQL 8.0 is not connected yet. Configure MySql:User & MySql:Password via 'dotnet user-secrets' and run 'dotnet dotnet-ef database update --project src/PharmaStock.MVC'.");
            ViewBag.DbConnected = false;
            return View(model);
        }

        ViewBag.DbConnected = true;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(
            model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            TempData["ToastSuccess"] = "Signed in successfully.";
            if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            {
                return Redirect(model.ReturnUrl);
            }
            return RedirectToAction("Index", "Home");
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Account is temporarily locked due to multiple invalid login attempts.");
            return View(model);
        }

        ModelState.AddModelError(string.Empty, "Invalid email or password.");
        return View(model);
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Register()
    {
        ViewBag.DbConnected = await CanConnectSafelyAsync();
        return View(new RegisterViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!await CanConnectSafelyAsync())
        {
            ModelState.AddModelError(string.Empty, "MySQL 8.0 is not connected yet.");
            ViewBag.DbConnected = false;
            return View(model);
        }

        ViewBag.DbConnected = true;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        // Security rule: public registration cannot assign the Admin role.
        if (!string.Equals(model.Role, Roles.Pharmacist, StringComparison.Ordinal) &&
            !string.Equals(model.Role, Roles.Supplier, StringComparison.Ordinal))
        {
            ModelState.AddModelError(nameof(model.Role), "Public registration only supports Pharmacist or Supplier roles.");
            return View(model);
        }

        foreach (var role in Roles.All)
        {
            if (!await _roleManager.RoleExistsAsync(role))
            {
                await _roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        int? matchedSupplierId = null;
        if (model.Role == Roles.Supplier)
        {
            var sup = await _db.Suppliers.AsNoTracking()
                .FirstOrDefaultAsync(s => s.Email == model.Email.Trim());
            matchedSupplierId = sup?.Id;
        }

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            FullName = model.FullName.Trim(),
            SupplierId = matchedSupplierId,
            EmailConfirmed = true
        };

        var createResult = await _userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            foreach (var error in createResult.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return View(model);
        }

        await _userManager.AddToRoleAsync(user, model.Role);
        await _signInManager.SignInAsync(user, isPersistent: false);
        TempData["ToastSuccess"] = $"Account created with role '{model.Role}'.";
        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        TempData["ToastInfo"] = "You have been signed out.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    [HttpGet]
    [Authorize(Roles = Roles.Admin)]
    [Route("users")]
    public async Task<IActionResult> Users()
    {
        var users = await _userManager.Users.OrderBy(u => u.Email).ToListAsync();
        var userRoles = new Dictionary<string, IList<string>>();
        foreach (var u in users)
        {
            userRoles[u.Id] = await _userManager.GetRolesAsync(u);
        }
        ViewBag.UserRoles = userRoles;
        ViewBag.Suppliers = await _db.Suppliers.AsNoTracking().OrderBy(s => s.Name).ToListAsync();
        return View(users);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    [ValidateAntiForgeryToken]
    [Route("users/create")]
    public async Task<IActionResult> CreateUser(AdminCreateUserViewModel model)
    {
        if (!ModelState.IsValid || !Roles.All.Contains(model.Role))
        {
            TempData["ToastError"] = "Please supply valid user details and role.";
            return RedirectToAction(nameof(Users));
        }

        foreach (var role in Roles.All)
        {
            if (!await _roleManager.RoleExistsAsync(role))
            {
                await _roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            FullName = model.FullName.Trim(),
            SupplierId = model.Role == Roles.Supplier ? model.SupplierId : null,
            EmailConfirmed = true
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            TempData["ToastError"] = string.Join("; ", result.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Users));
        }

        await _userManager.AddToRoleAsync(user, model.Role);
        TempData["ToastSuccess"] = $"User '{user.Email}' created with role '{model.Role}'.";
        return RedirectToAction(nameof(Users));
    }

    private async Task<bool> CanConnectSafelyAsync()
    {
        try
        {
            return await _db.Database.CanConnectAsync();
        }
        catch
        {
            return false;
        }
    }
}
