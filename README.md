# 🏥 OPD Management System

A web application for running a hospital **Outpatient Department (OPD)**: online and walk-in appointment booking, doctor consultations with printable prescriptions, lab reports, billing and an admin dashboard. Each role gets its own portal.

Built as my **internship project** with ASP.NET Core MVC.

![.NET](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet)
![C#](https://img.shields.io/badge/C%23-239120?logo=csharp&logoColor=white)
![SQL Server](https://img.shields.io/badge/SQL%20Server-CC2927?logo=microsoftsqlserver&logoColor=white)
![Bootstrap](https://img.shields.io/badge/Bootstrap-7952B3?logo=bootstrap&logoColor=white)

---

## ✨ Features

### 👤 Patient portal
- Self-registration and login (account, patient record and role created in one transaction)
- Online appointment booking with a live slot picker: booked times are shown in red and can't be chosen
- **20% advance payment** with bKash / Nagad transaction ID
- Reschedule or cancel an appointment (the slot is freed automatically)
- Medical records: prescriptions (view and download as PDF), lab reports and a "My medicines" list
- A patient sees only their own and their family's data

### 🧾 Reception desk
- Upcoming appointments for the next day or month
- Verify the advance payment and approve a booking in one click
- **Walk-in booking** for existing or new patients
- Upload lab report PDFs and mark them as handed to the patient

### 🩺 Doctor desk
- Sees only their own approved appointments, with patient search
- Consultation form (complaint, diagnosis, notes, prescription, tests advised, follow-up), open only on the appointment day
- Printable prescription

### 💳 Billing
- Collects the remaining fee after a completed consultation (advance already deducted)
- Printable receipt, one bill per appointment

### 🛠️ Admin dashboard
- Today's patients, slots, collections and staff at a glance
- Manage departments, doctors, consultation fees and each doctor's daily patient limit
- Add, disable and reset staff accounts (receptionist, billing)
- All appointments (search, paging, cancel) and the slots of any day
- Collection report, and daily, weekly, monthly or yearly **revenue PDF**

---

## 🔒 How double booking is prevented

Every doctor slot has an `IsBooked` flag, and a unique index stops the same slot from being created twice. Booking runs inside a **Serializable transaction**: the slot is locked, checked and marked booked in one step. If two patients try the same time at once, the second sees *"That time is no longer available."*

Slots are generated automatically for the next 31 days (20-minute slots, limited by each doctor's daily patient limit).

---

## 🧱 Tech stack

| Layer | Technology |
|---|---|
| Framework | ASP.NET Core MVC (.NET 9), Razor Pages |
| Language | C# |
| Database | SQL Server (LocalDB) with Entity Framework Core 9 (code-first migrations) |
| Authentication | ASP.NET Core Identity with role-based authorization |
| UI | Razor views, Bootstrap, custom CSS |

**Roles:** Administrator · Doctor · Receptionist · Billing Staff · Patient

---

## 📐 System design

The project's analysis and design diagrams are included in this repository:

| Diagram | |
|---|---|
| Entity Relationship Diagram | [OPD ERD.png](OPD%20ERD.png) |
| Class diagram | [OPD Class Diagram.png](OPD%20Class%20Diagram.png) |
| Data Flow Diagrams (Level 0–2) | [OPD DFD Diagrams/](OPD%20DFD%20Diagrams) |
| Activity diagrams | [Activity diagram/](Activity%20diagram) |
| Swimlane diagrams | [OPD Swimlane Diagrams/](OPD%20Swimlane%20Diagrams) |

![ERD](OPD%20ERD.png)

---

## 🚀 Run it locally

**Requirements:** [.NET 9 SDK](https://dotnet.microsoft.com/download) and SQL Server LocalDB (installed with Visual Studio).

```bash
git clone https://github.com/<your-username>/OPD-Management-System.git
cd OPD-Management-System/OPDManagementSystem
```

No passwords are stored in this repository. Set the first admin account with **user secrets**:

```bash
dotnet user-secrets set "BootstrapUsers:AdminEmail" "admin@example.com"
dotnet user-secrets set "BootstrapUsers:AdminPassword" "<choose-a-password>"
```

You can create demo staff in the same way (all optional):
`BootstrapUsers:ReceptionistEmail` / `ReceptionistPassword`, `BillingStaffEmail` / `BillingStaffPassword`, and `DoctorEmail` / `DoctorPassword` / `DoctorName`.

Then run:

```bash
dotnet run
```

On start-up the app applies the database migrations, creates the configured accounts (in Development only) and generates doctor slots. Open the URL shown in the terminal and log in.

> The bKash / Nagad numbers in `appsettings.json` are placeholders.

---

## 📁 Project structure

```
OPDManagementSystem/
├── Controllers/     Patient, Appointments, Receptionist, Doctor, Billing, Admin, MedicalRecordFiles
├── Models/          Entities (Patient, Doctor, Appointment, Bill …), rules and view models
├── Views/           Razor pages for each role
├── Areas/Identity/  Login and registration
├── Data/            OPDContext, DemoDataSeeder, SlotGenerator, DailyPatientLimit
├── Migrations/      EF Core database history
└── wwwroot/         CSS, JS, images
```

---

## 👩‍💻 Author

**Wafial Hasnat Laisa**, BSc in Computer Science and Engineering, IUBAT
