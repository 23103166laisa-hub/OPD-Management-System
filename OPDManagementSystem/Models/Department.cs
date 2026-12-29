using System.ComponentModel.DataAnnotations;

namespace OPDManagementSystem.Models;

public class Department
{
    public int DepartmentId { get; set; }
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;
    [StringLength(500)]
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<Doctor> Doctors { get; set; } = new List<Doctor>();
    public ICollection<Room> Rooms { get; set; } = new List<Room>();
}
