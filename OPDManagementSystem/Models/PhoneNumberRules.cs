namespace OPDManagementSystem.Models;

public static class PhoneNumberRules
{
    // Bangladesh mobile numbers: exactly 11 digits, starting with 013 through 019.
    // FEATURE 13: Bangladesh mobile number check (11 digits, starts with 013-019).
    public const string BangladeshMobilePattern = @"^01[3-9][0-9]{8}$";
    public const string BangladeshMobileError =
        "Enter a valid 11-digit Bangladesh mobile number, such as 01712345678.";
}
