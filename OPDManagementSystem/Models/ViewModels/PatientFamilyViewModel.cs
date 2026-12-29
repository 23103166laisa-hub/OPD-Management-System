namespace OPDManagementSystem.Models.ViewModels;

public class PatientFamilyViewModel
{
    public List<patient> Members { get; set; } = new();
    public PatientFamilyMemberViewModel NewMember { get; set; } = new();
}
