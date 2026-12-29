using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using OPDManagementSystem.Data;
using OPDManagementSystem.Models;

namespace OPDManagementSystem.Controllers
{
    [Authorize(Roles = "Administrator,Receptionist")]
    public class patientsController : Controller
    {
        private readonly OPDContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public patientsController(OPDContext context, UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // This legacy list is for hospital staff only. Patients use the private portal.
        public async Task<IActionResult> Index()
        {
            return View(await _context.Patients.ToListAsync());
        }

        // GET: patients/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var patient = await _context.Patients
                .FirstOrDefaultAsync(m => m.PatientId == id);
            if (patient == null)
            {
                return NotFound();
            }

            return View(patient);
        }

        // GET: patients/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: patients/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("PatientId,Name,Phone")] patient patient)
        {
            if (ModelState.IsValid)
            {
                _context.Add(patient);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(patient);
        }

        // GET: patients/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var patient = await _context.Patients.FindAsync(id);
            if (patient == null)
            {
                return NotFound();
            }
            return View(patient);
        }

        // POST: patients/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("PatientId,Name,Phone")] patient patient)
        {
            if (id != patient.PatientId)
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                return View(patient);
            }

            // Update only the edited fields so the login link (IdentityUserId) and Relationship are kept.
            var existing = await _context.Patients.FindAsync(id);
            if (existing == null)
            {
                return NotFound();
            }

            existing.Name = patient.Name.Trim();
            existing.Phone = patient.Phone.Trim();
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        // GET: patients/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var patient = await _context.Patients
                .FirstOrDefaultAsync(m => m.PatientId == id);
            if (patient == null)
            {
                return NotFound();
            }

            ViewBag.AppointmentCount = await _context.Appointments.CountAsync(a => a.PatientId == id);
            ViewBag.MedicalRecordCount = await _context.PatientMedicalRecords.CountAsync(r => r.PatientId == id);
            ViewBag.HasLoginAccount = !string.IsNullOrWhiteSpace(patient.IdentityUserId);

            return View(patient);
        }

        // POST: patients/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var patient = await _context.Patients.FindAsync(id);
            if (patient == null)
            {
                return NotFound();
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var linkedUserId = patient.IdentityUserId;
                var appointments = await _context.Appointments.Where(a => a.PatientId == id).ToListAsync();
                var medicalRecords = await _context.PatientMedicalRecords.Where(r => r.PatientId == id).ToListAsync();

                _context.Appointments.RemoveRange(appointments);
                _context.PatientMedicalRecords.RemoveRange(medicalRecords);
                _context.Patients.Remove(patient);
                await _context.SaveChangesAsync();

                if (!string.IsNullOrWhiteSpace(linkedUserId))
                {
                    var linkedUser = await _userManager.FindByIdAsync(linkedUserId);
                    if (linkedUser is not null)
                    {
                        var result = await _userManager.DeleteAsync(linkedUser);
                        if (!result.Succeeded)
                        {
                            await transaction.RollbackAsync();
                            TempData["ErrorMessage"] = "The patient could not be deleted. The linked login account could not be removed.";
                            return RedirectToAction(nameof(Delete), new { id });
                        }
                    }
                }

                await transaction.CommitAsync();
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "The patient could not be deleted because another record still refers to this patient.";
                return RedirectToAction(nameof(Delete), new { id });
            }

            TempData["SuccessMessage"] = "The patient and the linked appointments, medical records, and login account were deleted.";
            return RedirectToAction(nameof(Index));
        }
    }
}
