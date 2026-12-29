using System.ComponentModel.DataAnnotations;

namespace OPDManagementSystem.Models.ViewModels;

public class DoctorLoginViewModel
{
    [Required, EmailAddress]
    [Display(Name = "Email address")]
    public string Email { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Keep me signed in on this device")]
    public bool RememberMe { get; set; } = true;

    public string? ReturnUrl { get; set; }

    public bool AllowRegistration { get; set; }
}
