using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OPDManagementSystem.Models;

namespace OPDManagementSystem.Data;

public static class DemoDataSeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, bool isDevelopment)
    {
        var context = services.GetRequiredService<OPDContext>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

        foreach (var roleName in new[] { "Patient", "Receptionist", "Doctor", "BillingStaff", "Administrator" })
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new IdentityRole(roleName));
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException($"Could not create the {roleName} role: {string.Join("; ", result.Errors.Select(e => e.Description))}");
                }
            }
        }

        // Create or promote a receptionist account only when local development secrets are set.
        // Never put a default username or password in source control.
        var receptionistEmail = configuration["BootstrapUsers:ReceptionistEmail"]?.Trim();
        var receptionistPassword = configuration["BootstrapUsers:ReceptionistPassword"];
        if (isDevelopment && !string.IsNullOrWhiteSpace(receptionistEmail)
            && !string.IsNullOrWhiteSpace(receptionistPassword))
        {
            var userManager = services.GetRequiredService<UserManager<IdentityUser>>();
            var receptionist = await userManager.FindByEmailAsync(receptionistEmail);
            if (receptionist is null)
            {
                receptionist = new IdentityUser
                {
                    UserName = receptionistEmail,
                    Email = receptionistEmail,
                    EmailConfirmed = true
                };
                var createResult = await userManager.CreateAsync(receptionist, receptionistPassword);
                if (!createResult.Succeeded)
                {
                    throw new InvalidOperationException($"Could not create the configured development receptionist: {string.Join("; ", createResult.Errors.Select(e => e.Description))}");
                }
            }

            if (!await userManager.IsInRoleAsync(receptionist, "Receptionist"))
            {
                var roleResult = await userManager.AddToRoleAsync(receptionist, "Receptionist");
                if (!roleResult.Succeeded)
                {
                    throw new InvalidOperationException($"Could not assign the Receptionist role: {string.Join("; ", roleResult.Errors.Select(e => e.Description))}");
                }
            }
        }

        // Billing staff login: same rule, only from local development secrets.
        var billingEmail = configuration["BootstrapUsers:BillingStaffEmail"]?.Trim();
        var billingPassword = configuration["BootstrapUsers:BillingStaffPassword"];
        if (isDevelopment && !string.IsNullOrWhiteSpace(billingEmail) && !string.IsNullOrWhiteSpace(billingPassword))
        {
            var userManager = services.GetRequiredService<UserManager<IdentityUser>>();
            var billingUser = await userManager.FindByEmailAsync(billingEmail);
            if (billingUser is null)
            {
                billingUser = new IdentityUser { UserName = billingEmail, Email = billingEmail, EmailConfirmed = true };
                var createResult = await userManager.CreateAsync(billingUser, billingPassword);
                if (!createResult.Succeeded)
                {
                    throw new InvalidOperationException($"Could not create the configured development billing staff: {string.Join("; ", createResult.Errors.Select(e => e.Description))}");
                }
            }

            if (!await userManager.IsInRoleAsync(billingUser, "BillingStaff"))
            {
                var roleResult = await userManager.AddToRoleAsync(billingUser, "BillingStaff");
                if (!roleResult.Succeeded)
                {
                    throw new InvalidOperationException($"Could not assign the BillingStaff role: {string.Join("; ", roleResult.Errors.Select(e => e.Description))}");
                }
            }
        }

        // FEATURE 28: Admin (hospital head) login: same rule, only from local development secrets.
        var adminEmail = configuration["BootstrapUsers:AdminEmail"]?.Trim();
        var adminPassword = configuration["BootstrapUsers:AdminPassword"];
        if (isDevelopment && !string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
        {
            var userManager = services.GetRequiredService<UserManager<IdentityUser>>();
            var adminUser = await userManager.FindByEmailAsync(adminEmail);
            if (adminUser is null)
            {
                adminUser = new IdentityUser { UserName = adminEmail, Email = adminEmail, EmailConfirmed = true };
                var createResult = await userManager.CreateAsync(adminUser, adminPassword);
                if (!createResult.Succeeded)
                {
                    throw new InvalidOperationException($"Could not create the configured development admin: {string.Join("; ", createResult.Errors.Select(e => e.Description))}");
                }
            }
            // FEATURE 28: Keeps the admin password the same as in user secrets.
            else if (!await userManager.CheckPasswordAsync(adminUser, adminPassword))
            {
                // The admin password was changed in user secrets: use the new one and unlock the account.
                var resetToken = await userManager.GeneratePasswordResetTokenAsync(adminUser);
                var resetResult = await userManager.ResetPasswordAsync(adminUser, resetToken, adminPassword);
                if (!resetResult.Succeeded)
                {
                    throw new InvalidOperationException($"Could not update the configured development admin password: {string.Join("; ", resetResult.Errors.Select(e => e.Description))}");
                }
                await userManager.SetLockoutEndDateAsync(adminUser, null);
                await userManager.ResetAccessFailedCountAsync(adminUser);
            }

            if (!await userManager.IsInRoleAsync(adminUser, "Administrator"))
            {
                var roleResult = await userManager.AddToRoleAsync(adminUser, "Administrator");
                if (!roleResult.Succeeded)
                {
                    throw new InvalidOperationException($"Could not assign the Administrator role: {string.Join("; ", roleResult.Errors.Select(e => e.Description))}");
                }
            }
        }

        var departmentNames = new[]
        {
            "General Medicine", "Cardiology", "Dermatology", "Eye", "Gastroenterology",
            "General Surgery", "Haematology", "Hepatobiliary Surgery", "Medical", "Medical Oncology",
            "Nephrology", "Neuro Surgery", "Neurology", "Obstetrics and Gynaecology", "Orthopedic",
            "Pediatric Surgery", "Plastic Surgery", "Psychiatry", "Pulmonology", "Radiation Oncology",
            "Rheumatology", "Skin and VD", "Soldier's OPD", "Staff Surgeon", "Surgical Oncology",
            "Thoracic Surgery", "Urology"
        };

        foreach (var name in departmentNames)
        {
            if (!await context.Departments.AnyAsync(d => d.Name == name))
            {
                context.Departments.Add(new Department { Name = name, Description = $"{name} outpatient consultation" });
            }
        }
        await context.SaveChangesAsync();

        var doctors = new (string Name, string Specialty, string Department)[]
        {
            ("Dr. Samira Akter", "General Physician", "General Medicine"),
            ("Dr. Hasan Rahman", "Cardiologist", "Cardiology"),
            ("Dr. Nabila Islam", "Dermatologist", "Dermatology"),
            ("Dr. Farhan Ahmed", "Ophthalmologist", "Eye"),
            ("Dr. Nusrat Jahan", "Gastroenterologist", "Gastroenterology"),
            ("Dr. Mahmud Karim", "General Surgeon", "General Surgery"),
            ("Dr. Tania Sultana", "Haematologist", "Haematology"),
            ("Dr. Rafiq Uddin", "Hepatobiliary Surgeon", "Hepatobiliary Surgery"),
            ("Dr. Sharmeen Akter", "Medicine Specialist", "Medical"),
            ("Dr. Imran Hossain", "Medical Oncologist", "Medical Oncology"),
            ("Dr. Fahmida Yasmin", "Nephrologist", "Nephrology"),
            ("Dr. Saif Hasan", "Neurosurgeon", "Neuro Surgery"),
            ("Dr. Ayesha Rahman", "Neurologist", "Neurology"),
            ("Dr. Mitu Chowdhury", "Gynaecologist", "Obstetrics and Gynaecology"),
            ("Dr. Tanvir Islam", "Orthopedic Surgeon", "Orthopedic"),
            ("Dr. Jannatul Ferdous", "Pediatric Surgeon", "Pediatric Surgery"),
            ("Dr. Rezaul Karim", "Plastic Surgeon", "Plastic Surgery"),
            ("Dr. Sadia Mahmud", "Psychiatrist", "Psychiatry"),
            ("Dr. Arif Hossain", "Pulmonologist", "Pulmonology"),
            ("Dr. Mahbuba Akter", "Radiation Oncologist", "Radiation Oncology"),
            ("Dr. Kamal Hossain", "Rheumatologist", "Rheumatology"),
            ("Dr. Ruma Sarker", "Skin Specialist", "Skin and VD"),
            ("Dr. Aminul Haque", "OPD Physician", "Soldier's OPD"),
            ("Dr. Saiful Alam", "General Surgeon", "Staff Surgeon"),
            ("Dr. Sharmin Nahar", "Surgical Oncologist", "Surgical Oncology"),
            ("Dr. Zubair Ahmed", "Thoracic Surgeon", "Thoracic Surgery"),
            ("Dr. Nasima Begum", "Urologist", "Urology")
        };

        var departmentMap = await context.Departments.ToDictionaryAsync(d => d.Name, d => d.DepartmentId);
        foreach (var item in doctors)
        {
            if (!await context.Doctors.AnyAsync(d => d.Name == item.Name))
            {
                context.Doctors.Add(new Doctor
                {
                    Name = item.Name,
                    Specialty = item.Specialty,
                    DepartmentId = departmentMap[item.Department]
                });
            }
        }
        await context.SaveChangesAsync();

        // A doctor login is created only from local development secrets and linked to one seeded doctor profile.
        var doctorEmail = configuration["BootstrapUsers:DoctorEmail"]?.Trim();
        var doctorPassword = configuration["BootstrapUsers:DoctorPassword"];
        var doctorName = configuration["BootstrapUsers:DoctorName"]?.Trim();
        if (isDevelopment && !string.IsNullOrWhiteSpace(doctorEmail)
            && !string.IsNullOrWhiteSpace(doctorPassword) && !string.IsNullOrWhiteSpace(doctorName))
        {
            var doctorRecord = await context.Doctors.SingleOrDefaultAsync(d => d.Name == doctorName);
            if (doctorRecord is null)
            {
                throw new InvalidOperationException($"No seeded doctor named '{doctorName}' was found for the configured doctor account.");
            }

            var userManager = services.GetRequiredService<UserManager<IdentityUser>>();
            var doctorUser = await userManager.FindByEmailAsync(doctorEmail);
            if (doctorUser is null)
            {
                doctorUser = new IdentityUser
                {
                    UserName = doctorEmail,
                    Email = doctorEmail,
                    EmailConfirmed = true
                };
                var createResult = await userManager.CreateAsync(doctorUser, doctorPassword);
                if (!createResult.Succeeded)
                {
                    throw new InvalidOperationException($"Could not create the configured development doctor: {string.Join("; ", createResult.Errors.Select(e => e.Description))}");
                }
            }

            if (!await userManager.IsInRoleAsync(doctorUser, "Doctor"))
            {
                var roleResult = await userManager.AddToRoleAsync(doctorUser, "Doctor");
                if (!roleResult.Succeeded)
                {
                    throw new InvalidOperationException($"Could not assign the Doctor role: {string.Join("; ", roleResult.Errors.Select(e => e.Description))}");
                }
            }

            if (await userManager.IsInRoleAsync(doctorUser, "Patient"))
            {
                var patientRoleResult = await userManager.RemoveFromRoleAsync(doctorUser, "Patient");
                if (!patientRoleResult.Succeeded)
                {
                    throw new InvalidOperationException($"Could not remove the Patient role from the configured doctor account: {string.Join("; ", patientRoleResult.Errors.Select(e => e.Description))}");
                }
            }

            if (doctorRecord.IdentityUserId is not null && doctorRecord.IdentityUserId != doctorUser.Id)
            {
                throw new InvalidOperationException($"The doctor profile '{doctorName}' is already linked to another account.");
            }
            if (await context.Doctors.AnyAsync(d => d.IdentityUserId == doctorUser.Id && d.DoctorId != doctorRecord.DoctorId))
            {
                throw new InvalidOperationException("This login account is already linked to another doctor profile.");
            }

            doctorRecord.IdentityUserId = doctorUser.Id;
            await context.SaveChangesAsync();
        }

        // Rooms remain an internal scheduling detail; patients choose a doctor, not a room number.
        var departments = await context.Departments.OrderBy(d => d.DepartmentId).ToListAsync();
        foreach (var department in departments)
        {
            if (!await context.Rooms.AnyAsync(r => r.DepartmentId == department.DepartmentId))
            {
                context.Rooms.Add(new Room
                {
                    Name = $"Schedule {department.DepartmentId:00}",
                    DepartmentId = department.DepartmentId
                });
            }
        }
        await context.SaveChangesAsync();

        // FEATURE 02: Creates slots for the next 31 days for each active doctor, 20 minutes each.
        // The number of slots per day follows the doctor's daily limit (FEATURE 23). The code is in Data/SlotGenerator.cs.
        await SlotGenerator.EnsureSlotsAsync(context);
    }
}
