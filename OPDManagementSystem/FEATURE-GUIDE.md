# OPD Management System: Feature Guide


## Kivabe 5 second e code khujben

1. Nicher table theke feature er **number** din (jemon double booking = `FEATURE 01`).
2. Visual Studio te **Ctrl + Shift + F** chepe `FEATURE 01` likhe **Find All** din.
3. Niche shob jayga er list ashbe. Je kono line e double-click korlei sei code khulbe.

Aro duita shortcut:

- **Ctrl + M, O**: file er shob `#region` bondho kore. Tokhon controller ta shudhu ongsher naam er list hoye jay (jemon "Book an appointment", "Reschedule and cancel"). Je ongsho dorkar, setar `+` e click korun.
- **Ctrl + T**: method er naam likhe (jemon `IsValidAvailableSlot`) sorasori sekhane jan.

> Line number gulo ei guide lekhar shomoy er. Code bodlale line shore jete pare, kintu `FEATURE nn` search shob shomoy kaj korbe.

---

## Feature list

| # | Feature | Mul file |
|---|---|---|
| 01 | Ek slot e ekta-i appointment (double booking bondho) | AppointmentsController, ReceptionistController, AppointmentSlot, OPDContext |
| 02 | Doctor er shomoy (slot) nije nije toiri hoy | SlotGenerator, DemoDataSeeder |
| 03 | Appointment er status: Booked → Approved → Completed / Cancelled | Appointment.cs |
| 04 | Receptionist appointment Approve kore | ReceptionistController |
| 05 | Doctor shudhu nijer Approved appointment dekhe | DoctorController |
| 06 | Consultation save hole appointment Completed | DoctorController |
| 07 | Prescription ar Tests advised patient er records e jay | DoctorController |
| 08 | Prescription print | DoctorController, PrintPrescription.cshtml |
| 09 | Patient shudhu nijer ar family er data dekhe | PatientController, AppointmentsController |
| 10 | Patient registration (ek transaction e) | Register.cshtml.cs |
| 11 | Login er por role onujayi page | Login.cshtml.cs, _LoginRoleTabs.cshtml |
| 12 | Doctor login er niyom | DoctorController |
| 13 | Bangladesh phone number check | PhoneNumberRules.cs |
| 14 | Receptionist Lab report PDF upload kore | ReceptionistController, MedicalReportPdf.cs |
| 15 | Report PDF ke khulte parbe | MedicalRecordFilesController |
| 16 | My medicines (prescription theke) | PatientController |
| 17 | Cancel / Reschedule korle slot abar khali hoy | AppointmentsController, ReceptionistController |
| 18 | Walk-in booking (reception e notun patient) | ReceptionistController |
| 19 | Billing staff offline payment ney ar receipt print kore | BillingController, Bill.cs |
| 20 | Admin dashboard (aj er patient, slot, taka, staff) | AdminController, Views/Admin/Index |
| 21 | Admin: shob appointment dekha ("One day" / "All appointments" tab, 50 ta kore page), search ar cancel | AdminController, Views/Admin/Appointments |
| 22 | Admin: ek diner slot, ke book koreche | AdminController, Views/Admin/Slots |
| 23 | Doctor er daily patient limit (set ar shob booking e check) | AdminController, DailyPatientLimit, SlotGenerator, Doctor.cs |
| 24 | Admin: department wise doctor list, notun doctor ar department add | AdminController, Views/Admin/Doctors, DoctorForm |
| 25 | Admin: receptionist ar billing staff add, disable, notun password | AdminController, Views/Admin/Staff, AccountForm |
| 26 | Admin: patient list | AdminController, Views/Admin/Patients |
| 27 | Admin: collection report (koto taka) | AdminController, Views/Admin/Collections |
| 28 | Admin login, login er por Admin page, menu | DemoDataSeeder, Login.cshtml.cs, HomeController, _Layout |
| 29 | Doctor er consultation fee (admin set kore) | AdminController, Views/Admin/Fees, Doctor.cs, AdvancePolicy |
| 30 | Booking er shomoy 20% advance (bKash/Nagad TrxID) | AppointmentsController, Views/Appointments/Book, AdvancePayment.cs |
| 31 | Receptionist advance Verify / Reject, tarpor Approve | ReceptionistController, Views/Receptionist/AppointmentDetails |
| 32 | Billing e baki taka, receipt ar collection e advance | BillingController, BillingViewModels, Views/Admin/Collections |
| 33 | Reception desk e upcoming appointment (porer din/mash) | ReceptionistController `Index`, Views/Receptionist/Index, _DeskAppointmentRow |
| 34 | Doctor desk e nijer upcoming appointment ar patient search | DoctorController `Index`, Views/Doctor/Index, DoctorDashboardViewModel |
| 35 | Online booking e ek click e Approve (advance verify + approve) | ReceptionistController `VerifyAndApprove`, _DeskAppointmentRow, AppointmentDetails |
| 36 | Consultation/prescription shudhu appointment er dine (age shudhu dekha) | DoctorController `ConsultationOpen`, `Details`, `SaveConsultation`; Views/Doctor/Details, Index |
| 37 | Patient er prescription PDF: View ar Download | MedicalRecordFilesController `Prescription`, Models/PrescriptionPdf, PatientController `Records`, Views/Patient/Records |
| 38 | Reception er Lab reports page: print ar patient ke deya; patient shudhu lab report dekhe | ReceptionistController `LabReports`, `SetReportCollected`; Views/Receptionist/LabReports, _ReportCollection; PatientController `Records` |
| 39 | Admin: daily, weekly, monthly, yearly revenue PDF | AdminController `Revenue`, `RevenuePdf`; AdminRevenueViewModel, RevenueReportPdf, PdfWriter; Views/Admin/Revenue |

---

## FEATURE 01: Ek slot e multiple appointment neya jay na

**Supervisor ke uttor (1 line):** Protiti slot er `IsBooked` flag ache. Booking er shomoy Serializable transaction e slot lock kore `IsValidAvailableSlot` diye check kora hoy booked kina. Tarpor `IsBooked = true` kora hoy, tai duijon eki shomoy nite pare na.

| Stor | Kothay | Ki kore |
|---|---|---|
| 1. Data | [Models/AppointmentSlot.cs:13](Models/AppointmentSlot.cs) | `IsBooked` field: slot booked kina |
| 2. Database rule | [Data/OPDContext.cs:68](Data/OPDContext.cs) | Ekoi doctor + room + shomoy er slot duibar toiri hoy na (unique index) |
| 3. Page | [Views/Appointments/Book.cshtml:218](Views/Appointments/Book.cshtml) | Booked shomoy lal ar click kora jay na |
| 3. Page data | [Controllers/AppointmentsController.cs:271](Controllers/AppointmentsController.cs) | `DaySlots`: protiti shomoy er `IsBooked` pathay |
| 4. **Mul check** | [Controllers/AppointmentsController.cs:340](Controllers/AppointmentsController.cs) | `IsValidAvailableSlot`: `!slot.IsBooked` na hole booking hoy na |
| 5. **Lock** | [Controllers/AppointmentsController.cs:88](Controllers/AppointmentsController.cs) | `IsolationLevel.Serializable` transaction |
| 5. Check | [Controllers/AppointmentsController.cs:92](Controllers/AppointmentsController.cs) | Booked hole "That time is no longer available" |
| 5. Booked kora | [Controllers/AppointmentsController.cs:107](Controllers/AppointmentsController.cs) | `slot!.IsBooked = true;` |
| Receptionist | [Controllers/ReceptionistController.cs:246](Controllers/ReceptionistController.cs) | Walk-in booking eo eki niyom |
| Receptionist page | [Views/Receptionist/_AppointmentForm.cshtml:157](Views/Receptionist/_AppointmentForm.cshtml) | Booked shomoy lal |

**Duijon eksathe book korle:** prothomjon slot lock kore booked kore. Ditiyojon opekkha kore, tarpor dekhe `IsBooked = true`, tai tar booking hoy na.

---

## FEATURE 02: Doctor er slot toiri
[Data/SlotGenerator.cs:6](Data/SlotGenerator.cs): app chalu holei (DemoDataSeeder theke) porer 31 din, protiti active doctor er jonno slot toiri hoy, protitar duration 20 minute. Dine kotota slot hobe ta admin er daily limit (FEATURE 23) onujayi; default 5 ta (9, 10, 11, 2, 3 ta). Admin notun doctor add korle ba limit barale ei code abar chole.
[Data/SlotGenerator.cs:64](Data/SlotGenerator.cs): par hoye jaoa shomoy ar age theke thaka slot bad dey, tai duplicate hoy na.
Doctor nije schedule bodlate pare na, karon hospital fixed shomoy dey.

## FEATURE 03: Appointment status
[Models/Appointment.cs:18](Models/Appointment.cs): `Booked` (patient/receptionist book korle) → `Approved` (receptionist) → `Completed` (doctor consultation save korle). Ba je kono shomoy `Cancelled`.

## FEATURE 04: Receptionist Approve
[Controllers/ReceptionistController.cs:484](Controllers/ReceptionistController.cs): shudhu `Booked` appointment `Approved` hoy. Er porei doctor appointment ta dekhte pay.

## FEATURE 05: Doctor er desk
[Controllers/DoctorController.cs:164](Controllers/DoctorController.cs): `Slot.DoctorId == doctor.DoctorId && Status == Approved`. Mane nijer ar Approved appointment-i shudhu dekhay.

## FEATURE 06: Consultation save
[Controllers/DoctorController.cs:260](Controllers/DoctorController.cs): save korle `Status = Completed`. Chief complaint, Diagnosis ar Notes lagbei. Prescription, Tests advised ar Follow-up optional.

## FEATURE 07: Prescription ar Tests advised patient er records e
[Controllers/DoctorController.cs:367](Controllers/DoctorController.cs): `SyncConsultationRecordAsync` prescription ar test gulo patient er Medical records e create/update kore. Khali hole muche dey.

## FEATURE 08: Prescription print
Search `FEATURE 08`: `DoctorController` er "Print prescription" region ar [Views/Doctor/PrintPrescription.cshtml](Views/Doctor/PrintPrescription.cshtml).

## FEATURE 09: Patient shudhu nijer data dekhe
[Controllers/PatientController.cs:228](Controllers/PatientController.cs) ar [Controllers/AppointmentsController.cs:297](Controllers/AppointmentsController.cs): `OwnedPatients()` = `IdentityUserId == login kora user`. Shob query er shuru ekhan theke, tai onner data ashe na.

## FEATURE 10: Patient registration
[Areas/Identity/Pages/Account/Register.cshtml.cs:49](Areas/Identity/Pages/Account/Register.cshtml.cs): login account, Patient row ar "Patient" role ek transaction e toiri hoy. Kono ekta fail korle shob ager obosthay fire jay.

## FEATURE 11: Login er por kon page
[Areas/Identity/Pages/Account/Login.cshtml.cs:52](Areas/Identity/Pages/Account/Login.cshtml.cs): Admin → Admin dashboard, Doctor → Doctor desk, Receptionist → Reception desk, Billing staff → Billing desk, baki → Patient portal.
Login page er Patient/Doctor tab: [Views/Shared/_LoginRoleTabs.cshtml](Views/Shared/_LoginRoleTabs.cshtml).

## FEATURE 12: Doctor login
[Controllers/DoctorController.cs:54](Controllers/DoctorController.cs): account e Doctor role thakte hobe ar ekta active doctor profile er sathe link thakte hobe.

## FEATURE 13: Phone number
[Models/PhoneNumberRules.cs:6](Models/PhoneNumberRules.cs): `^01[3-9][0-9]{8}$`, mane 11 digit, 013–019 diye shuru.

## FEATURE 14: Report PDF upload
- [Controllers/ReceptionistController.cs:103](Controllers/ReceptionistController.cs): `AddRecord`, shudhu Lab Report.
- [Controllers/ReceptionistController.cs:123](Controllers/ReceptionistController.cs): shudhu report delete kora jay.
- [Models/MedicalReportPdf.cs:15](Models/MedicalReportPdf.cs): PDF check (file lagbe, `.pdf`, 10 MB porjonto, `%PDF-` diye shuru).

## FEATURE 15: Report PDF ke dekhte parbe
[Controllers/MedicalRecordFilesController.cs:95](Controllers/MedicalRecordFilesController.cs): receptionist shob, doctor shudhu nijer patient er, patient nijer ar family er. Onno keu dekhle "Not found".

## FEATURE 16: My medicines
[Controllers/PatientController.cs:233](Controllers/PatientController.cs): doctor er prescription er protiti line ekta medicine hishebe dekhay, "Prescribed by" doctor er naam shoho.

## FEATURE 17: Cancel / Reschedule
- [Controllers/AppointmentsController.cs:171](Controllers/AppointmentsController.cs): reschedule e purono slot khali ar notun slot booked.
- [Controllers/AppointmentsController.cs:225](Controllers/AppointmentsController.cs): cancel e slot khali.
- Receptionist: [ReceptionistController.cs:342](Controllers/ReceptionistController.cs) (`Reschedule`), 401 (`Cancel`). Admin o cancel korte pare (FEATURE 21).

## FEATURE 18: Walk-in booking
Search `FEATURE 18`: `ReceptionistController` er "Walk-in booking" region. Existing patient ba notun patient (naam + phone) er jonno reception theke booking.

## FEATURE 19: Billing
Search `FEATURE 19`. [Controllers/BillingController.cs](Controllers/BillingController.cs): shudhu `Completed` ar unpaid appointment billing desk e ashe. Amount likhe "Payment received" dile `Bills` table e save hoy. Ek appointment e ekta-i bill (unique index, [Data/OPDContext.cs](Data/OPDContext.cs)).

## FEATURE 20–28: Admin (hospital head)
Shob admin page [Controllers/AdminController.cs](Controllers/AdminController.cs) e, `[Authorize(Roles = "Administrator")]` tai onno keu dhukte pare na. Protiti feature er nijer `#region` ache, region er naam e feature number lekha.

| # | Feature | Kothay |
|---|---|---|
| 20 | Dashboard | `AdminController` "Dashboard" region, `Views/Admin/Index.cshtml` |
| 21 | Appointment list ("All appointments" tab e shob diner, notun age) ar cancel (cancel e slot khali) | "Appointments and cancel" region, `Views/Admin/Appointments.cshtml` |
| 22 | Ek diner slot | "Slots of a day" region, `Views/Admin/Slots.cshtml` |
| 23 | Daily patient limit | "Daily patient limit" region; `Doctor.DailyPatientLimit` ([Models/Doctor.cs](Models/Doctor.cs)); check: [Data/DailyPatientLimit.cs](Data/DailyPatientLimit.cs), `AppointmentsController` ar `ReceptionistController` e `FEATURE 23`; slot: [Data/SlotGenerator.cs](Data/SlotGenerator.cs) |
| 24 | Doctor list, notun doctor ar department add | "Doctors and departments" region, `Views/Admin/Doctors.cshtml`, `DoctorForm.cshtml` |
| 25 | Staff add, disable/enable, notun password | "Staff" region, `Views/Admin/Staff.cshtml`, `AccountForm.cshtml` |
| 26 | Patient list | "Patients" region, `Views/Admin/Patients.cshtml` |
| 27 | Collection report | "Collections report" region, `Views/Admin/Collections.cshtml` |
| 28 | Admin login ar menu | `DemoDataSeeder` (user-secrets `BootstrapUsers:AdminEmail/AdminPassword`), `Login.cshtml.cs`, `HomeController`, `_Layout.cshtml` |

## FEATURE 29–32: 20% advance payment
Patient online booking er shomoy doctor er fee er 20% bKash/Nagad e dey, jate na ashleo doctor kichu pay. Ferot hoy na. Walk-in e lage na. Niyom ek jaygay: [Data/AdvancePolicy.cs](Data/AdvancePolicy.cs). Table: [Models/AdvancePayment.cs](Models/AdvancePayment.cs), migration `20261214090000_AddAdvancePayment`.

| # | Feature | Kothay |
|---|---|---|
| 29 | Doctor fee | `AdminController` "Doctor fees (FEATURE 29)" region, `Views/Admin/Fees.cshtml`, `Doctor.ConsultationFee` ([Models/Doctor.cs](Models/Doctor.cs)), Add doctor form |
| 30 | Booking e advance | `AppointmentsController` `Book` (POST), `Cancel`, `Doctors`; `Views/Appointments/Book.cshtml` (step 5), `Index.cshtml`; hospital er number `appsettings.json` → `AdvancePayment` |
| 31 | Reception check | `ReceptionistController` "Check the 20% advance (FEATURE 31)" region ar `Approve`; `Views/Receptionist/AppointmentDetails.cshtml`, `Index.cshtml` |
| 32 | Billing ar report | `CollectPaymentViewModel` (Fee, AdvancePaid, Remaining), `Views/Billing/Collect.cshtml`, `Receipt.cshtml`; `AdminController` "Collections report" region, `Views/Admin/Collections.cshtml` |

## FEATURE 33–39: Notun jog howa

| # | Feature | Kothay |
|---|---|---|
| 33 | Reception desk e upcoming appointment | [Controllers/ReceptionistController.cs:26](Controllers/ReceptionistController.cs) `Index`, `Views/Receptionist/_DeskAppointmentRow.cshtml` |
| 34 | Doctor desk e upcoming appointment ar search | [Controllers/DoctorController.cs:164](Controllers/DoctorController.cs) `Index`, `Views/Doctor/Index.cshtml` |
| 35 | Ek click e Approve (advance verify + approve) | [Controllers/ReceptionistController.cs:547](Controllers/ReceptionistController.cs) `VerifyAndApprove` |
| 36 | Consultation shudhu appointment er din theke | [Controllers/DoctorController.cs:407](Controllers/DoctorController.cs) `ConsultationOpen`, `Views/Doctor/Details.cshtml` |
| 37 | Prescription PDF | [Controllers/MedicalRecordFilesController.cs:57](Controllers/MedicalRecordFilesController.cs) `Prescription`, [Models/PrescriptionPdf.cs](Models/PrescriptionPdf.cs) |
| 38 | Lab reports ar patient ke deya | [Controllers/ReceptionistController.cs:172](Controllers/ReceptionistController.cs) `LabReports`, `SetReportCollected`, `Views/Receptionist/LabReports.cshtml` |
| 39 | Revenue report PDF | [Controllers/AdminController.cs:581](Controllers/AdminController.cs) `Revenue`, `RevenuePdf`, [Models/RevenueReportPdf.cs](Models/RevenueReportPdf.cs) |

---

## Project er folder ek najore

| Folder / File | Ki ache |
|---|---|
| `Program.cs` | App start: database, login, migration, seeder |
| `Controllers/` | Logic: Patient, Appointments, Receptionist, Doctor, MedicalRecordFiles, Billing, Admin |
| `Models/` | Table er class (Patient, Doctor, Appointment ...) ar rule (PhoneNumberRules, MedicalReportPdf) |
| `Models/ViewModels/` | Page e data pathanor class |
| `Views/` | Page (HTML + Razor), protiti controller er naame folder |
| `Areas/Identity/` | Patient Login ar Register |
| `Data/` | `OPDContext` (database niyom), `DemoDataSeeder` (shuru-r data), `SlotGenerator` (slot toiri), `DailyPatientLimit` (dine kotojon) |
| `Migrations/` | Database change er history |
| `wwwroot/css/site.css` | Design |
