using System.ComponentModel.DataAnnotations;
using OPDManagementSystem.Models;

namespace OPDManagementSystem.Models.ViewModels;

public class PatientProfileViewModel
{
    public int? PatientId { get; set; }

    [Required, StringLength(100)]
    [Display(Name = "Full name")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = PhoneNumberRules.BangladeshMobileError)]
    [RegularExpression(PhoneNumberRules.BangladeshMobilePattern, ErrorMessage = PhoneNumberRules.BangladeshMobileError)]
    [Display(Name = "Phone number")]
    public string Phone { get; set; } = string.Empty;

    [EmailAddress]
    public string? Email { get; set; }
}
