namespace OPDManagementSystem.Models
{
    public class patient

    {
        public int PatientId { get; set; }
        public string Name { get; set; } = string.Empty;
        [System.ComponentModel.DataAnnotations.Required(ErrorMessage = PhoneNumberRules.BangladeshMobileError)]
        [System.ComponentModel.DataAnnotations.RegularExpression(PhoneNumberRules.BangladeshMobilePattern, ErrorMessage = PhoneNumberRules.BangladeshMobileError)]
        public string Phone { get; set; } = string.Empty;
        [System.ComponentModel.DataAnnotations.StringLength(30)]
        public string Relationship { get; set; } = "Self";
        [System.ComponentModel.DataAnnotations.StringLength(450)]
        public string? IdentityUserId { get; set; }
    }
}
