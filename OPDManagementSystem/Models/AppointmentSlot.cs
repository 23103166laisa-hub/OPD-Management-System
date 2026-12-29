namespace OPDManagementSystem.Models;

public class AppointmentSlot
{
    public int AppointmentSlotId { get; set; }
    public int DoctorId { get; set; }
    public Doctor? Doctor { get; set; }
    public int RoomId { get; set; }
    public Room? Room { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    // FEATURE 01: true = this time is taken. One slot can have only one active appointment.
    public bool IsBooked { get; set; }
}
