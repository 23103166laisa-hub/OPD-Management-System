using System.ComponentModel.DataAnnotations;

namespace OPDManagementSystem.Models;

public class Room
{
    public int RoomId { get; set; }
    [Required, StringLength(80)]
    public string Name { get; set; } = string.Empty;
    public int DepartmentId { get; set; }
    public Department? Department { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<AppointmentSlot> Slots { get; set; } = new List<AppointmentSlot>();
}
