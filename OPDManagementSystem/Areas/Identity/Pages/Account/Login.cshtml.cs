using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace OPDManagementSystem.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class LoginModel : PageModel
{
    private readonly SignInManager<IdentityUser> _signInManager;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly ILogger<LoginModel> _logger;

    public LoginModel(SignInManager<IdentityUser> signInManager, UserManager<IdentityUser> userManager, ILogger<LoginModel> logger)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _logger = logger;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await _signInManager.PasswordSignInAsync(
            Input.Email,
            Input.Password,
            Input.RememberMe,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            _logger.LogInformation("A user signed in.");
            if (!string.IsNullOrWhiteSpace(ReturnUrl)) return LocalRedirect(ReturnUrl);

            var user = await _userManager.FindByEmailAsync(Input.Email);
            // FEATURE 11: After login, each role goes to its own page (Admin, Doctor, Receptionist, Billing staff, Patient).
            // FEATURE 28: Admin goes to the Admin dashboard.
            if (user is not null && await _userManager.IsInRoleAsync(user, "Administrator"))
                return RedirectToAction("Index", "Admin");

            if (user is not null && await _userManager.IsInRoleAsync(user, "Doctor"))
                return RedirectToAction("Index", "Doctor");

            if (user is not null && await _userManager.IsInRoleAsync(user, "Receptionist"))
                return RedirectToAction("Index", "Receptionist");

            if (user is not null && await _userManager.IsInRoleAsync(user, "BillingStaff"))
                return RedirectToAction("Index", "Billing");

            return RedirectToAction("Index", "Patient");
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "This account is temporarily locked. Please try again later.");
        }
        else
        {
            ModelState.AddModelError(string.Empty, "The email or password is incorrect.");
        }

        return Page();
    }

    public class InputModel
    {
        [Required(ErrorMessage = "Enter your email address.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Enter your password.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Display(Name = "Keep me signed in on this device")]
        public bool RememberMe { get; set; } = true;
    }
}
