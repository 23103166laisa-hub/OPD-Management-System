using System.ComponentModel.DataAnnotations;
using OPDManagementSystem.Models;

namespace OPDManagementSystem.Models.ViewModels;

public class ReceptionistEditPatientViewModel
{
    public int PatientId { get; set; }

    [Required, StringLength(100)]
    [Display(Name = "Patient name")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = PhoneNumberRules.BangladeshMobileError)]
    [RegularExpression(PhoneNumberRules.BangladeshMobilePattern, ErrorMessage = PhoneNumberRules.BangladeshMobileError)]
    [Display(Name = "Phone number")]
    public string Phone { get; set; } = string.Empty;

    public string? Email { get; set; }
}
