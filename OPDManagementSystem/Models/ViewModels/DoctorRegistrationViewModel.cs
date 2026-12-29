using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace OPDManagementSystem.Models.ViewModels;

public class DoctorRegistrationViewModel
{
    [Required(ErrorMessage = "Choose your doctor profile.")]
    [Display(Name = "Doctor profile")]
    public int? DoctorId { get; set; }

    [Required, EmailAddress, StringLength(256)]
    [Display(Name = "Email address")]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [BindNever]
    public List<Doctor> AvailableDoctors { get; set; } = [];
}
