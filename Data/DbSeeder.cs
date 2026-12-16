using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Data;

public static class DbSeeder
{
    public const string DemoPassword = "MediLinkDemo!2026";

    public static async Task SeedAsync(IServiceProvider services, bool resetExisting = false)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MediLinkDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var qrService = scope.ServiceProvider.GetRequiredService<QrCodeService>();

        if (resetExisting)
        {
            await db.Database.EnsureDeletedAsync();
        }

        await db.Database.MigrateAsync();

        // 1. Seed Roles
        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // 2. Seed or refresh Two Virtual Hospitals (preserving existing GUIDs and relationships)
        var sjghId = Guid.Parse("11111111-1111-1111-1111-111111111101");
        var hvmcId = Guid.Parse("22222222-2222-2222-2222-222222222202");

        if (!await db.Hospitals.AnyAsync())
        {
            var sjgh = new Hospital
            {
                Id = sjghId,
                Code = "SJGH",
                Name = "مستشفى القاهرة الافتراضي",
                FacilityType = "مستشفى طوارئ ورعاية حادة افتراضي",
                Address = "١٠٠ شارع التحرير الافتراضي، القاهرة (بيئة تجريبية)",
                Phone = "(555) 010-1000",
                ConfiguredServices = "Emergency Medicine, Cardiology, Neurology, General Surgery, Internal Medicine, Orthopedics"
            };

            var hvmc = new Hospital
            {
                Id = hvmcId,
                Code = "HVMC",
                Name = "مستشفى الإسكندرية الافتراضي",
                FacilityType = "مركز تخصصات ورعاية ثالثية افتراضي",
                Address = "٤٥٠ طريق الكورنيش الافتراضي، الإسكندرية (بيئة تجريبية)",
                Phone = "(555) 020-2000",
                ConfiguredServices = "Oncology, Pediatrics, Pulmonology, Nephrology, Cardiology, Psychiatry, Rehabilitation"
            };

            db.Hospitals.AddRange(sjgh, hvmc);
            await db.SaveChangesAsync();
        }
        else
        {
            var sjgh = await db.Hospitals.FirstOrDefaultAsync(h => h.Id == sjghId);
            if (sjgh is not null)
            {
                sjgh.Name = "مستشفى القاهرة الافتراضي";
                sjgh.FacilityType = "مستشفى طوارئ ورعاية حادة افتراضي";
                sjgh.Address = "١٠٠ شارع التحرير الافتراضي، القاهرة (بيئة تجريبية)";
            }

            var hvmc = await db.Hospitals.FirstOrDefaultAsync(h => h.Id == hvmcId);
            if (hvmc is not null)
            {
                hvmc.Name = "مستشفى الإسكندرية الافتراضي";
                hvmc.FacilityType = "مركز تخصصات ورعاية ثالثية افتراضي";
                hvmc.Address = "٤٥٠ طريق الكورنيش الافتراضي، الإسكندرية (بيئة تجريبية)";
            }

            await db.SaveChangesAsync();
        }

        var hospitals = await db.Hospitals.ToDictionaryAsync(h => h.Code, h => h);
        var sjghHospital = hospitals["SJGH"];
        var hvmcHospital = hospitals["HVMC"];

        // 3. Seed or refresh Demo Users with Egyptian Arabic Names (preserving IDs and emails)
        var demoUsers = new (string Email, string FullName, string JobTitle, string Role, Guid HospitalId)[]
        {
            // مستشفى القاهرة الافتراضي (SJGH)
            ("admin.sjgh@medilink.demo", "أ. هدى الشريف (تجريبي)", "مدير نظم المستشفى", AppRoles.HospitalAdministrator, sjghHospital.Id),
            ("nurse.sjgh@medilink.demo", "الممرضة سارة علي (تجريبي)", "ممرضة طوارئ واستقبال", AppRoles.Nurse, sjghHospital.Id),
            ("doctor.sjgh@medilink.demo", "د. أحمد سامي (تجريبي)", "أخصائي باطنة وطوارئ", AppRoles.Doctor, sjghHospital.Id),
            ("intake.sjgh@medilink.demo", "أ. طارق منصور (تجريبي)", "منسق استقبال التحويلات", AppRoles.ReceivingHospitalStaff, sjghHospital.Id),
            ("security.sjgh@medilink.demo", "م. كريم عبد الرحمن (تجريبي)", "مسؤول أمن المعلومات والمراجعة", AppRoles.ITSecurityAdministrator, sjghHospital.Id),

            // مستشفى الإسكندرية الافتراضي (HVMC)
            ("admin.hvmc@medilink.demo", "أ. خالد نصر (تجريبي)", "مدير المستشفى", AppRoles.HospitalAdministrator, hvmcHospital.Id),
            ("nurse.hvmc@medilink.demo", "الممرض عمر حسن (تجريبي)", "ممرض رعاية متخصصة", AppRoles.Nurse, hvmcHospital.Id),
            ("doctor.hvmc@medilink.demo", "د. منى فؤاد (تجريبي)", "أخصائي أمراض صدرية", AppRoles.Doctor, hvmcHospital.Id),
            ("intake.hvmc@medilink.demo", "أ. يمنى عادل (تجريبي)", "منسق استقبال التحويلات", AppRoles.ReceivingHospitalStaff, hvmcHospital.Id),
            ("security.hvmc@medilink.demo", "م. مازن توفيق (تجريبي)", "مسؤول أمن المعلومات", AppRoles.ITSecurityAdministrator, hvmcHospital.Id)
        };

        var userMap = new Dictionary<string, ApplicationUser>();
        foreach (var spec in demoUsers)
        {
            var existing = await userManager.FindByEmailAsync(spec.Email);
            if (existing is null)
            {
                existing = new ApplicationUser
                {
                    UserName = spec.Email,
                    Email = spec.Email,
                    EmailConfirmed = true,
                    FullName = spec.FullName,
                    JobTitle = spec.JobTitle,
                    HospitalId = spec.HospitalId,
                    IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow.AddDays(-14)
                };

                var createResult = await userManager.CreateAsync(existing, DemoPassword);
                if (!createResult.Succeeded)
                {
                    var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed seeding demo user {spec.Email}: {errors}");
                }

                await userManager.AddToRoleAsync(existing, spec.Role);
            }
            else if (existing.FullName != spec.FullName || existing.JobTitle != spec.JobTitle)
            {
                existing.FullName = spec.FullName;
                existing.JobTitle = spec.JobTitle;
                await userManager.UpdateAsync(existing);
            }

            userMap[spec.Email] = existing;
        }

        // 4. Seed Synthetic Patients, Medical Records, Encounters, Referrals & Audit Events
        if (!await db.Patients.AnyAsync())
        {
            var sjghDoc = userMap["doctor.sjgh@medilink.demo"];
            var sjghNurse = userMap["nurse.sjgh@medilink.demo"];
            var hvmcDoc = userMap["doctor.hvmc@medilink.demo"];
            var hvmcNurse = userMap["nurse.hvmc@medilink.demo"];
            var hvmcIntake = userMap["intake.hvmc@medilink.demo"];
            var sjghIntake = userMap["intake.sjgh@medilink.demo"];

            var now = DateTime.UtcNow;

            var p1 = CreateSyntheticPatient("ML-1001", "Arthur", "Pendelton", new DateOnly(1958, 4, 12), "Male",
                "(555) 201-0101", "arthur.pendelton@synthetic.local", "12 Oakwood Lane, Virtual City",
                "Martha Pendelton", "(555) 201-0199", sjghHospital.Id, sjghNurse.Id, qrService.GenerateOpaqueToken(),
                "O+", "Requires renal dose adjustments; carries emergency alert bracelet.");

            p1.MedicalRecord!.Allergies.Add(new PatientAllergy { Allergen = "Penicillin", Reaction = "Anaphylaxis / airway swelling", Severity = AllergySeverity.LifeThreatening, IsVerified = true });
            p1.MedicalRecord.Allergies.Add(new PatientAllergy { Allergen = "Contrast Dye", Reaction = "Moderate urticaria", Severity = AllergySeverity.Moderate, IsVerified = true });
            p1.MedicalRecord.Conditions.Add(new ChronicCondition { ConditionName = "Chronic Kidney Disease (Stage 3)", Status = ConditionStatus.Managed, DiagnosedDate = new DateOnly(2021, 6, 10), Notes = "Monitored quarterly" });
            p1.MedicalRecord.Conditions.Add(new ChronicCondition { ConditionName = "Hypertension", Status = ConditionStatus.Managed, DiagnosedDate = new DateOnly(2016, 2, 18) });
            p1.MedicalRecord.Medications.Add(new CurrentMedication { MedicationName = "Lisinopril", Dosage = "10 mg", Frequency = "Once daily", Route = "Oral", PrescribedBy = sjghDoc.FullName, IsActive = true });
            p1.MedicalRecord.Medications.Add(new CurrentMedication { MedicationName = "Amlodipine", Dosage = "5 mg", Frequency = "Once daily", Route = "Oral", PrescribedBy = sjghDoc.FullName, IsActive = true });
            p1.MedicalRecord.Surgeries.Add(new PreviousSurgery { ProcedureName = "Appendectomy", SurgeryYear = 1998, FacilityName = "St. Jude Virtual General Hospital" });

            var p2 = CreateSyntheticPatient("ML-1002", "Beatrice", "Lin", new DateOnly(1974, 9, 23), "Female",
                "(555) 201-0102", "beatrice.lin@synthetic.local", "88 Cedar Court, Virtual City",
                "Kevin Lin", "(555) 201-0188", sjghHospital.Id, sjghNurse.Id, qrService.GenerateOpaqueToken(),
                "A+", "Peak flow diary maintained by patient.");

            p2.MedicalRecord!.Allergies.Add(new PatientAllergy { Allergen = "Aspirin", Reaction = "Bronchospasm", Severity = AllergySeverity.Severe, IsVerified = true });
            p2.MedicalRecord.Conditions.Add(new ChronicCondition { ConditionName = "Persistent Asthma", Status = ConditionStatus.Active, DiagnosedDate = new DateOnly(2012, 11, 3) });
            p2.MedicalRecord.Conditions.Add(new ChronicCondition { ConditionName = "Type 2 Diabetes", Status = ConditionStatus.Managed, DiagnosedDate = new DateOnly(2019, 5, 14) });
            p2.MedicalRecord.Medications.Add(new CurrentMedication { MedicationName = "Albuterol Inhaler", Dosage = "90 mcg", Frequency = "As needed (PRN)", Route = "Inhaled", PrescribedBy = sjghDoc.FullName, IsActive = true });
            p2.MedicalRecord.Medications.Add(new CurrentMedication { MedicationName = "Metformin", Dosage = "500 mg", Frequency = "Twice daily", Route = "Oral", PrescribedBy = sjghDoc.FullName, IsActive = true });

            var p3 = CreateSyntheticPatient("ML-1003", "Carlos", "Mendez", new DateOnly(1965, 1, 30), "Male",
                "(555) 201-0103", "carlos.mendez@synthetic.local", "410 Pine Crest Rd, Virtual City",
                "Sofia Mendez", "(555) 201-0177", sjghHospital.Id, sjghNurse.Id, qrService.GenerateOpaqueToken(),
                "B-", "Routine oncology screening follow-up requested.");
            p3.MedicalRecord!.Conditions.Add(new ChronicCondition { ConditionName = "Hypertension", Status = ConditionStatus.Managed });
            p3.MedicalRecord.Medications.Add(new CurrentMedication { MedicationName = "Losartan", Dosage = "50 mg", Frequency = "Once daily", Route = "Oral", IsActive = true });
            p3.MedicalRecord.Surgeries.Add(new PreviousSurgery { ProcedureName = "Cholecystectomy", SurgeryYear = 2015, FacilityName = "St. Jude Virtual General Hospital" });

            var p4 = CreateSyntheticPatient("ML-1004", "Dahlia", "Kowalski", new DateOnly(1989, 12, 5), "Female",
                "(555) 201-0104", null, "22 Riverview Terrace, Virtual City",
                "Marek Kowalski", "(555) 201-0166", sjghHospital.Id, sjghNurse.Id, qrService.GenerateOpaqueToken(),
                "O-", "No known drug allergies reported at intake.");

            var p5 = CreateSyntheticPatient("ML-2001", "Evelyn", "Mercer", new DateOnly(1951, 7, 19), "Female",
                "(555) 302-0201", "evelyn.mercer@synthetic.local", "915 Harbor Point, Virtual Bay",
                "Grace Mercer", "(555) 302-0299", hvmcHospital.Id, hvmcNurse.Id, qrService.GenerateOpaqueToken(),
                "AB+", "Uses supplemental oxygen at night.");
            p5.MedicalRecord!.Allergies.Add(new PatientAllergy { Allergen = "Sulfa", Reaction = "Generalized rash", Severity = AllergySeverity.Moderate, IsVerified = true });
            p5.MedicalRecord.Conditions.Add(new ChronicCondition { ConditionName = "COPD", Status = ConditionStatus.Active, DiagnosedDate = new DateOnly(2018, 3, 21) });
            p5.MedicalRecord.Conditions.Add(new ChronicCondition { ConditionName = "Atrial Fibrillation", Status = ConditionStatus.Managed, DiagnosedDate = new DateOnly(2020, 8, 9) });
            p5.MedicalRecord.Medications.Add(new CurrentMedication { MedicationName = "Apixaban", Dosage = "5 mg", Frequency = "Twice daily", Route = "Oral", PrescribedBy = hvmcDoc.FullName, IsActive = true });
            p5.MedicalRecord.Surgeries.Add(new PreviousSurgery { ProcedureName = "Pacemaker Implantation", SurgeryYear = 2022, FacilityName = "Harborview Virtual Medical Center" });

            var p6 = CreateSyntheticPatient("ML-2002", "Farid", "Hassan", new DateOnly(1982, 3, 8), "Male",
                "(555) 302-0202", "farid.hassan@synthetic.local", "304 Bayshore Dr, Virtual Bay",
                "Layla Hassan", "(555) 302-0288", hvmcHospital.Id, hvmcNurse.Id, qrService.GenerateOpaqueToken(),
                "A-", "Post-orthopedic follow-up pending.");
            p6.MedicalRecord!.Allergies.Add(new PatientAllergy { Allergen = "Latex", Reaction = "Contact dermatitis", Severity = AllergySeverity.Mild, IsVerified = true });
            p6.MedicalRecord.Medications.Add(new CurrentMedication { MedicationName = "Atorvastatin", Dosage = "20 mg", Frequency = "Once daily", Route = "Oral", IsActive = true });

            var p7 = CreateSyntheticPatient("ML-2003", "Gloria", "Bennett", new DateOnly(2016, 10, 14), "Female",
                "(555) 302-0203", "parent.bennett@synthetic.local", "77 Lighthouse Way, Virtual Bay",
                "Rachel Bennett", "(555) 302-0277", hvmcHospital.Id, hvmcNurse.Id, qrService.GenerateOpaqueToken(),
                "O+", "Pediatric patient — guardian accompanies all visits.");
            p7.MedicalRecord!.Allergies.Add(new PatientAllergy { Allergen = "Peanuts", Reaction = "Severe anaphylaxis", Severity = AllergySeverity.LifeThreatening, IsVerified = true });
            p7.MedicalRecord.Conditions.Add(new ChronicCondition { ConditionName = "Pediatric Asthma", Status = ConditionStatus.Managed, DiagnosedDate = new DateOnly(2022, 4, 2) });

            var p8 = CreateSyntheticPatient("ML-2004", "Henrik", "Solberg", new DateOnly(1969, 6, 27), "Male",
                "(555) 302-0204", "henrik.solberg@synthetic.local", "19 North Pier St, Virtual Bay",
                "Ingrid Solberg", "(555) 302-0266", hvmcHospital.Id, hvmcNurse.Id, qrService.GenerateOpaqueToken(),
                "B+", null);
            p8.MedicalRecord!.Conditions.Add(new ChronicCondition { ConditionName = "Hypothyroidism", Status = ConditionStatus.Managed });
            p8.MedicalRecord.Medications.Add(new CurrentMedication { MedicationName = "Levothyroxine", Dosage = "75 mcg", Frequency = "Once daily", Route = "Oral", IsActive = true });

            db.Patients.AddRange(p1, p2, p3, p4, p5, p6, p7, p8);

            // Seed Encounters
            db.Encounters.AddRange(
                new Encounter
                {
                    PatientId = p1.Id,
                    HospitalId = sjghHospital.Id,
                    DoctorUserId = sjghDoc.Id,
                    EncounterDateUtc = now.AddDays(-5),
                    ChiefComplaint = "Elevated serum creatinine and mild peripheral edema",
                    Diagnosis = "Chronic Kidney Disease Stage 3b progression check",
                    TreatmentOrFollowUpNotes = "Reviewed medication list; nephrology specialty consultation requested at Harborview.",
                    ReferralRequired = true
                },
                new Encounter
                {
                    PatientId = p2.Id,
                    HospitalId = sjghHospital.Id,
                    DoctorUserId = sjghDoc.Id,
                    EncounterDateUtc = now.AddDays(-3),
                    ChiefComplaint = "Persistent nocturnal wheezing and reduced peak flow",
                    Diagnosis = "Moderate persistent asthma exacerbation",
                    TreatmentOrFollowUpNotes = "Stabilized in acute bay; referred to Pulmonology for step-up evaluation.",
                    ReferralRequired = true
                },
                new Encounter
                {
                    PatientId = p3.Id,
                    HospitalId = sjghHospital.Id,
                    DoctorUserId = sjghDoc.Id,
                    EncounterDateUtc = now.AddDays(-7),
                    ChiefComplaint = "Incidental pulmonary nodule noted on baseline imaging",
                    Diagnosis = "Solitary pulmonary nodule requiring specialty biopsy review",
                    TreatmentOrFollowUpNotes = "Discussed diagnostic pathway with patient; oncology consultation initiated.",
                    ReferralRequired = true
                },
                new Encounter
                {
                    PatientId = p5.Id,
                    HospitalId = hvmcHospital.Id,
                    DoctorUserId = hvmcDoc.Id,
                    EncounterDateUtc = now.AddDays(-4),
                    ChiefComplaint = "Transient dizziness and intermittent palpitations",
                    Diagnosis = "Atrial fibrillation with rate fluctuation",
                    TreatmentOrFollowUpNotes = "Referred to St. Jude Neurology/Acute Care for neurovascular clearance.",
                    ReferralRequired = true
                },
                new Encounter
                {
                    PatientId = p6.Id,
                    HospitalId = hvmcHospital.Id,
                    DoctorUserId = hvmcDoc.Id,
                    EncounterDateUtc = now.AddDays(-2),
                    ChiefComplaint = "Right knee mechanical locking after minor fall",
                    Diagnosis = "Suspected meniscal tear",
                    TreatmentOrFollowUpNotes = "Immobilizer applied; referred to St. Jude Orthopedics.",
                    ReferralRequired = true
                }
            );

            // Seed Referrals across all workflow states
            var r1 = new Referral
            {
                ReferralNumber = "REF-2026-0001",
                PatientId = p1.Id,
                FromHospitalId = sjghHospital.Id,
                ToHospitalId = hvmcHospital.Id,
                ReferringDoctorId = sjghDoc.Id,
                RequiredSpecialty = "Nephrology",
                Urgency = ReferralUrgency.Urgent,
                Reason = "Progressive decline in eGFR requiring tertiary nephrology evaluation",
                ReferralNote = "Please review recent renal profile and antihypertensive regimen.",
                Status = ReferralStatus.Pending,
                AttemptNumber = 1,
                CreatedAtUtc = now.AddDays(-4),
                UpdatedAtUtc = now.AddDays(-4),
                SharedSelection = new ReferralSharedSelection
                {
                    ShareAllergies = true,
                    ShareConditions = true,
                    ShareMedications = true,
                    ShareSurgeries = false,
                    ShareGeneralNotes = true,
                    ShareRecentEncounters = true
                },
                StatusHistory =
                [
                    new ReferralStatusHistory
                    {
                        FromStatus = null,
                        ToStatus = ReferralStatus.Pending,
                        ActorUserId = sjghDoc.Id,
                        ActorName = sjghDoc.FullName,
                        ActorRole = AppRoles.GetDisplayName(AppRoles.Doctor),
                        NoteOrReason = "Initial referral submitted.",
                        AttemptNumber = 1,
                        ChangedAtUtc = now.AddDays(-4)
                    }
                ]
            };

            var r2 = new Referral
            {
                ReferralNumber = "REF-2026-0002",
                PatientId = p2.Id,
                FromHospitalId = sjghHospital.Id,
                ToHospitalId = hvmcHospital.Id,
                ReferringDoctorId = sjghDoc.Id,
                RequiredSpecialty = "Pulmonology",
                Urgency = ReferralUrgency.Urgent,
                Reason = "Refractory nocturnal asthma symptoms despite inhaled therapy",
                ReferralNote = "Patient has documented severe aspirin sensitivity.",
                Status = ReferralStatus.Accepted,
                AttemptNumber = 1,
                CreatedAtUtc = now.AddDays(-3),
                UpdatedAtUtc = now.AddDays(-2),
                SharedSelection = new ReferralSharedSelection
                {
                    ShareAllergies = true,
                    ShareConditions = true,
                    ShareMedications = true,
                    ShareSurgeries = false,
                    ShareGeneralNotes = false,
                    ShareRecentEncounters = true
                },
                StatusHistory =
                [
                    new ReferralStatusHistory
                    {
                        FromStatus = null,
                        ToStatus = ReferralStatus.Pending,
                        ActorUserId = sjghDoc.Id,
                        ActorName = sjghDoc.FullName,
                        ActorRole = AppRoles.GetDisplayName(AppRoles.Doctor),
                        NoteOrReason = "Initial referral submitted.",
                        AttemptNumber = 1,
                        ChangedAtUtc = now.AddDays(-3)
                    },
                    new ReferralStatusHistory
                    {
                        FromStatus = ReferralStatus.Pending,
                        ToStatus = ReferralStatus.Accepted,
                        ActorUserId = hvmcIntake.Id,
                        ActorName = hvmcIntake.FullName,
                        ActorRole = AppRoles.GetDisplayName(AppRoles.ReceivingHospitalStaff),
                        NoteOrReason = "Accepted by Pulmonology intake desk.",
                        AttemptNumber = 1,
                        ChangedAtUtc = now.AddDays(-2)
                    }
                ]
            };

            var r3 = new Referral
            {
                ReferralNumber = "REF-2026-0003",
                PatientId = p3.Id,
                FromHospitalId = sjghHospital.Id,
                ToHospitalId = hvmcHospital.Id,
                ReferringDoctorId = sjghDoc.Id,
                RequiredSpecialty = "Oncology",
                Urgency = ReferralUrgency.Emergency,
                Reason = "Pulmonary mass evaluation requiring oncology staging clinic",
                ReferralNote = "Urgent biopsy scheduling requested.",
                Status = ReferralStatus.Rejected,
                RejectionReason = "Incomplete imaging reference and recent encounter history not shared; please attach encounter summary and confirm specialty clinic priority.",
                AttemptNumber = 1,
                CreatedAtUtc = now.AddDays(-6),
                UpdatedAtUtc = now.AddDays(-5),
                SharedSelection = new ReferralSharedSelection
                {
                    ShareAllergies = true,
                    ShareConditions = true,
                    ShareMedications = true,
                    ShareSurgeries = true,
                    ShareGeneralNotes = false,
                    ShareRecentEncounters = false
                },
                StatusHistory =
                [
                    new ReferralStatusHistory
                    {
                        FromStatus = null,
                        ToStatus = ReferralStatus.Pending,
                        ActorUserId = sjghDoc.Id,
                        ActorName = sjghDoc.FullName,
                        ActorRole = AppRoles.GetDisplayName(AppRoles.Doctor),
                        NoteOrReason = "Initial referral submitted.",
                        AttemptNumber = 1,
                        ChangedAtUtc = now.AddDays(-6)
                    },
                    new ReferralStatusHistory
                    {
                        FromStatus = ReferralStatus.Pending,
                        ToStatus = ReferralStatus.Rejected,
                        ActorUserId = hvmcIntake.Id,
                        ActorName = hvmcIntake.FullName,
                        ActorRole = AppRoles.GetDisplayName(AppRoles.ReceivingHospitalStaff),
                        NoteOrReason = "Incomplete imaging reference and recent encounter history not shared; please attach encounter summary and confirm specialty clinic priority.",
                        AttemptNumber = 1,
                        ChangedAtUtc = now.AddDays(-5)
                    }
                ]
            };

            var r4 = new Referral
            {
                ReferralNumber = "REF-2026-0004",
                PatientId = p5.Id,
                FromHospitalId = hvmcHospital.Id,
                ToHospitalId = sjghHospital.Id,
                ReferringDoctorId = hvmcDoc.Id,
                RequiredSpecialty = "Neurology",
                Urgency = ReferralUrgency.Urgent,
                Reason = "Transient dizziness and neurovascular assessment in AFib patient",
                ReferralNote = "Anticoagulated with Apixaban; pacemaker in place since 2022.",
                Status = ReferralStatus.InProgress,
                AttemptNumber = 1,
                CreatedAtUtc = now.AddDays(-4),
                UpdatedAtUtc = now.AddDays(-1),
                SharedSelection = new ReferralSharedSelection
                {
                    ShareAllergies = true,
                    ShareConditions = true,
                    ShareMedications = true,
                    ShareSurgeries = true,
                    ShareGeneralNotes = true,
                    ShareRecentEncounters = true
                },
                StatusHistory =
                [
                    new ReferralStatusHistory
                    {
                        FromStatus = null,
                        ToStatus = ReferralStatus.Pending,
                        ActorUserId = hvmcDoc.Id,
                        ActorName = hvmcDoc.FullName,
                        ActorRole = AppRoles.GetDisplayName(AppRoles.Doctor),
                        NoteOrReason = "Initial referral submitted.",
                        AttemptNumber = 1,
                        ChangedAtUtc = now.AddDays(-4)
                    },
                    new ReferralStatusHistory
                    {
                        FromStatus = ReferralStatus.Pending,
                        ToStatus = ReferralStatus.Accepted,
                        ActorUserId = sjghIntake.Id,
                        ActorName = sjghIntake.FullName,
                        ActorRole = AppRoles.GetDisplayName(AppRoles.ReceivingHospitalStaff),
                        NoteOrReason = "Neurology slot confirmed.",
                        AttemptNumber = 1,
                        ChangedAtUtc = now.AddDays(-3)
                    },
                    new ReferralStatusHistory
                    {
                        FromStatus = ReferralStatus.Accepted,
                        ToStatus = ReferralStatus.InProgress,
                        ActorUserId = sjghIntake.Id,
                        ActorName = sjghIntake.FullName,
                        ActorRole = AppRoles.GetDisplayName(AppRoles.ReceivingHospitalStaff),
                        NoteOrReason = "Patient checked in at SJGH Neurology clinic.",
                        AttemptNumber = 1,
                        ChangedAtUtc = now.AddDays(-1)
                    }
                ]
            };

            var r5 = new Referral
            {
                ReferralNumber = "REF-2026-0005",
                PatientId = p6.Id,
                FromHospitalId = hvmcHospital.Id,
                ToHospitalId = sjghHospital.Id,
                ReferringDoctorId = hvmcDoc.Id,
                RequiredSpecialty = "Orthopedics",
                Urgency = ReferralUrgency.Routine,
                Reason = "Right knee orthopedic evaluation following fall",
                ReferralNote = "Completed initial consultation and follow-up plan.",
                Status = ReferralStatus.Completed,
                AttemptNumber = 1,
                CreatedAtUtc = now.AddDays(-10),
                UpdatedAtUtc = now.AddDays(-2),
                SharedSelection = new ReferralSharedSelection
                {
                    ShareAllergies = true,
                    ShareConditions = false,
                    ShareMedications = true,
                    ShareSurgeries = false,
                    ShareGeneralNotes = false,
                    ShareRecentEncounters = true
                },
                StatusHistory =
                [
                    new ReferralStatusHistory
                    {
                        FromStatus = null,
                        ToStatus = ReferralStatus.Pending,
                        ActorUserId = hvmcDoc.Id,
                        ActorName = hvmcDoc.FullName,
                        ActorRole = AppRoles.GetDisplayName(AppRoles.Doctor),
                        NoteOrReason = "Initial referral submitted.",
                        AttemptNumber = 1,
                        ChangedAtUtc = now.AddDays(-10)
                    },
                    new ReferralStatusHistory
                    {
                        FromStatus = ReferralStatus.Pending,
                        ToStatus = ReferralStatus.Accepted,
                        ActorUserId = sjghIntake.Id,
                        ActorName = sjghIntake.FullName,
                        ActorRole = AppRoles.GetDisplayName(AppRoles.ReceivingHospitalStaff),
                        NoteOrReason = "Orthopedics appointment scheduled.",
                        AttemptNumber = 1,
                        ChangedAtUtc = now.AddDays(-8)
                    },
                    new ReferralStatusHistory
                    {
                        FromStatus = ReferralStatus.Accepted,
                        ToStatus = ReferralStatus.InProgress,
                        ActorUserId = sjghIntake.Id,
                        ActorName = sjghIntake.FullName,
                        ActorRole = AppRoles.GetDisplayName(AppRoles.ReceivingHospitalStaff),
                        NoteOrReason = "Orthopedic assessment underway.",
                        AttemptNumber = 1,
                        ChangedAtUtc = now.AddDays(-5)
                    },
                    new ReferralStatusHistory
                    {
                        FromStatus = ReferralStatus.InProgress,
                        ToStatus = ReferralStatus.Completed,
                        ActorUserId = sjghIntake.Id,
                        ActorName = sjghIntake.FullName,
                        ActorRole = AppRoles.GetDisplayName(AppRoles.ReceivingHospitalStaff),
                        NoteOrReason = "Orthopedic consultation completed and summary returned.",
                        AttemptNumber = 1,
                        ChangedAtUtc = now.AddDays(-2)
                    }
                ]
            };

            db.Referrals.AddRange(r1, r2, r3, r4, r5);

            // Seed initial non-clinical audit events
            db.AuditEvents.AddRange(
                new AuditEvent
                {
                    TimestampUtc = now.AddDays(-4),
                    ActorUserId = sjghDoc.Id,
                    ActorIdentifier = sjghDoc.Email!,
                    ActorRole = AppRoles.Doctor,
                    HospitalId = sjghHospital.Id,
                    Action = AuditActions.ReferralCreated,
                    TargetEntityType = "Referral",
                    TargetEntityId = r1.ReferralNumber,
                    Outcome = AuditOutcome.Success,
                    Summary = "Created referral REF-2026-0001 from SJGH to HVMC."
                },
                new AuditEvent
                {
                    TimestampUtc = now.AddDays(-2),
                    ActorUserId = hvmcIntake.Id,
                    ActorIdentifier = hvmcIntake.Email!,
                    ActorRole = AppRoles.ReceivingHospitalStaff,
                    HospitalId = hvmcHospital.Id,
                    Action = AuditActions.ReferralStatusChanged,
                    TargetEntityType = "Referral",
                    TargetEntityId = r2.ReferralNumber,
                    Outcome = AuditOutcome.Success,
                    Summary = "Referral REF-2026-0002 transitioned from Pending to Accepted."
                },
                new AuditEvent
                {
                    TimestampUtc = now.AddDays(-5),
                    ActorUserId = hvmcIntake.Id,
                    ActorIdentifier = hvmcIntake.Email!,
                    ActorRole = AppRoles.ReceivingHospitalStaff,
                    HospitalId = hvmcHospital.Id,
                    Action = AuditActions.ReferralRejected,
                    TargetEntityType = "Referral",
                    TargetEntityId = r3.ReferralNumber,
                    Outcome = AuditOutcome.Success,
                    Summary = "Referral REF-2026-0003 rejected by HVMC intake review."
                },
                new AuditEvent
                {
                    TimestampUtc = now.AddDays(-1),
                    ActorUserId = sjghNurse.Id,
                    ActorIdentifier = sjghNurse.Email!,
                    ActorRole = AppRoles.Nurse,
                    HospitalId = sjghHospital.Id,
                    Action = AuditActions.EmergencySummaryViewed,
                    TargetEntityType = "Patient",
                    TargetEntityId = p1.PatientIdentifier,
                    Outcome = AuditOutcome.Success,
                    Summary = "Emergency QR summary accessed for patient ML-1001."
                },
                new AuditEvent
                {
                    TimestampUtc = now.AddHours(-12),
                    ActorUserId = null,
                    ActorIdentifier = "unknown.user@medilink.demo",
                    ActorRole = "Unauthenticated",
                    HospitalId = null,
                    Action = AuditActions.SignInFailed,
                    TargetEntityType = "System",
                    TargetEntityId = "Auth",
                    Outcome = AuditOutcome.Failed,
                    Summary = "Failed sign-in attempt recorded during synthetic seed setup."
                }
            );

            await db.SaveChangesAsync();
        }

        // 5. Idempotently update known synthetic demo patients to Egyptian Arabic names & short codes (SJ-xxxx / HV-xxxx)
        var egyptianDemoUpdates = new Dictionary<string, (string SynId, string First, string Last, string Address, string EmgName)>
        {
            ["ML-1001"] = ("SJ-1001", "أحمد", "حسن", "١٢ شارع النيل الافتراضي، القاهرة", "محمود حسن"),
            ["ML-1002"] = ("SJ-1002", "سارة", "إبراهيم", "٨٨ شارع المعز الافتراضي، القاهرة", "إبراهيم عادل"),
            ["ML-1003"] = ("SJ-1003", "كريم", "علي", "٤١٠ شارع الهرم الافتراضي، الجيزة", "ياسمين علي"),
            ["ML-1004"] = ("SJ-1004", "مريم", "خالد", "٢٢ شارع الميرغني الافتراضي، القاهرة", "خالد فوزي"),
            ["ML-2001"] = ("HV-2001", "منى", "محمود", "٩١٥ طريق الكورنيش الافتراضي، الإسكندرية", "هند محمود"),
            ["ML-2002"] = ("HV-2002", "محمود", "مصطفى", "٣٠٤ شارع فؤاد الافتراضي، الإسكندرية", "ليلى مصطفى"),
            ["ML-2003"] = ("HV-2003", "يوسف", "السيد", "٧٧ شارع المنتزه الافتراضي، الإسكندرية", "رانيا السيد"),
            ["ML-2004"] = ("HV-2004", "عمر", "فاروق", "١٩ شارع محطة الرمل الافتراضي، الإسكندرية", "نادية فاروق"),
            ["ML-2005"] = ("HV-2005", "نورهان", "محمد", "٥١٢ شارع سموحة الافتراضي، الإسكندرية", "طارق محمد")
        };

        var existingPatients = await db.Patients
            .Include(p => p.Hospital)
            .Include(p => p.LinkedUser)
            .ToListAsync();
        var updatedPatients = false;
        foreach (var p in existingPatients)
        {
            if (egyptianDemoUpdates.TryGetValue(p.PatientIdentifier, out var spec))
            {
                if (p.SyntheticIdentityNumber != spec.SynId || p.FirstName != spec.First || p.LastName != spec.Last)
                {
                    p.SyntheticIdentityNumber = spec.SynId;
                    p.FirstName = spec.First;
                    p.LastName = spec.Last;
                    p.Address = spec.Address;
                    p.EmergencyContactName = spec.EmgName;
                    updatedPatients = true;
                }

                if (p.LinkedUser is not null && p.LinkedUser.FullName != $"{spec.First} {spec.Last}")
                {
                    p.LinkedUser.FullName = $"{spec.First} {spec.Last}";
                    await userManager.UpdateAsync(p.LinkedUser);
                }
            }
            else if (string.IsNullOrWhiteSpace(p.SyntheticIdentityNumber))
            {
                var prefix = p.Hospital?.Code == "HVMC" ? "HV" : "SJ";
                var suffix = p.PatientIdentifier.Replace("ML-", string.Empty, StringComparison.OrdinalIgnoreCase);
                p.SyntheticIdentityNumber = $"{prefix}-{suffix}";
                updatedPatients = true;
            }
        }
        if (updatedPatients)
        {
            await db.SaveChangesAsync();
        }

        // 6. Idempotently seed 2 demonstration-only Patient Portal accounts (1:1 linked)
        var patientPortalDemos = new (string PatientIdentifier, string Email)[]
        {
            ("ML-1001", "patient.arthur@medilink.demo"),
            ("ML-2001", "patient.evelyn@medilink.demo")
        };

        foreach (var spec in patientPortalDemos)
        {
            var pat = existingPatients.FirstOrDefault(p => p.PatientIdentifier == spec.PatientIdentifier);
            if (pat is null || !string.IsNullOrEmpty(pat.LinkedUserId))
            {
                continue;
            }

            var portalUser = await userManager.FindByEmailAsync(spec.Email);
            if (portalUser is null)
            {
                portalUser = new ApplicationUser
                {
                    UserName = spec.Email,
                    Email = spec.Email,
                    EmailConfirmed = true,
                    FullName = pat.FullName,
                    JobTitle = "Patient Portal User",
                    HospitalId = pat.HospitalId,
                    IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow
                };

                var createResult = await userManager.CreateAsync(portalUser, DemoPassword);
                if (!createResult.Succeeded)
                {
                    var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed seeding demo patient account {spec.Email}: {errors}");
                }

                await userManager.AddToRoleAsync(portalUser, AppRoles.Patient);
            }

            pat.LinkedUserId = portalUser.Id;
            pat.AccountActivatedAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        // 7. Idempotently add Phase 2 demo partner-hospital patient (ML-2005) & sample TemporaryEmergencyCase
        if (!await db.Patients.AnyAsync(p => p.PatientIdentifier == "ML-2005"))
        {
            var hvmcNurse = userMap["nurse.hvmc@medilink.demo"];
            var hvmcDoc = userMap["doctor.hvmc@medilink.demo"];
            var p9 = CreateSyntheticPatient(
                "ML-2005", "Nora", "Al-Sayed", new DateOnly(1979, 8, 15), "Female",
                "(555) 302-0205", "nora.alsayed@synthetic.local", "512 Marina Promenade, Virtual Bay",
                "Tariq Al-Sayed", "(555) 302-0255", hvmcHospital.Id, hvmcNurse.Id, qrService.GenerateOpaqueToken(),
                "A+", "Partner-hospital emergency intake demo patient (HVMC).");
            p9.MedicalRecord!.Allergies.Add(new PatientAllergy { Allergen = "Ibuprofen", Reaction = "Angioedema / lip swelling", Severity = AllergySeverity.Severe, IsVerified = true });
            p9.MedicalRecord.Conditions.Add(new ChronicCondition { ConditionName = "Type 1 Diabetes", Status = ConditionStatus.Managed, DiagnosedDate = new DateOnly(2005, 9, 10) });
            p9.MedicalRecord.Conditions.Add(new ChronicCondition { ConditionName = "Hypothyroidism", Status = ConditionStatus.Managed });
            p9.MedicalRecord.Medications.Add(new CurrentMedication { MedicationName = "Insulin Glargine", Dosage = "18 units", Frequency = "Once daily at bedtime", Route = "Subcutaneous", PrescribedBy = hvmcDoc.FullName, IsActive = true });
            p9.MedicalRecord.Medications.Add(new CurrentMedication { MedicationName = "Levothyroxine", Dosage = "100 mcg", Frequency = "Once daily", Route = "Oral", PrescribedBy = hvmcDoc.FullName, IsActive = true });

            db.Patients.Add(p9);
            await db.SaveChangesAsync();
        }

        if (!await db.TemporaryEmergencyCases.AnyAsync())
        {
            var sjghNurse = userMap["nurse.sjgh@medilink.demo"];
            db.TemporaryEmergencyCases.Add(new TemporaryEmergencyCase
            {
                TempCaseNumber = "TEMP-2026-0001",
                HospitalId = sjghHospital.Id,
                CreatedByUserId = sjghNurse.Id,
                CreatedByRole = AppRoles.GetDisplayName(AppRoles.Nurse),
                IdentityStatus = "Unverified",
                ApproximateLabel = "Unidentified Male Arrival — Triage Bay 1 (Demo)",
                EstimatedAgeOrDobNote = "Approx. 45-55",
                Gender = "Male",
                TriageChiefComplaint = "Acute dizziness without QR card or synthetic ID",
                ActiveCareContext = "Emergency stabilization — identity pending verification",
                InitialCareNotes = "Synthetic demo temporary case; not linked to any patient record or portal account.",
                IsResolved = false,
                CreatedAtUtc = DateTime.UtcNow.AddHours(-6)
            });
            await db.SaveChangesAsync();
        }
    }

    private static Patient CreateSyntheticPatient(
        string identifier,
        string firstName,
        string lastName,
        DateOnly dob,
        string gender,
        string phone,
        string? email,
        string address,
        string emergencyContactName,
        string emergencyContactPhone,
        Guid hospitalId,
        string createdByUserId,
        string emergencyToken,
        string? bloodType,
        string? generalNotes)
    {
        var suffix = identifier.Replace("ML-", string.Empty, StringComparison.OrdinalIgnoreCase);
        var hospitalCode = hospitalId == Guid.Parse("11111111-1111-1111-1111-111111111101") ? "SJ" : "HV";
        var patient = new Patient
        {
            PatientIdentifier = identifier,
            SyntheticIdentityNumber = $"{hospitalCode}-{suffix}",
            FirstName = firstName,
            LastName = lastName,
            DateOfBirth = dob,
            Gender = gender,
            Phone = phone,
            Email = email,
            Address = address,
            EmergencyContactName = emergencyContactName,
            EmergencyContactPhone = emergencyContactPhone,
            HospitalId = hospitalId,
            CreatedByUserId = createdByUserId,
            EmergencyToken = emergencyToken,
            CreatedAtUtc = DateTime.UtcNow.AddDays(-10),
            UpdatedAtUtc = DateTime.UtcNow.AddDays(-2)
        };

        patient.MedicalRecord = new MedicalRecord
        {
            PatientId = patient.Id,
            BloodType = bloodType,
            GeneralNotes = generalNotes,
            UpdatedByUserId = createdByUserId,
            UpdatedAtUtc = DateTime.UtcNow.AddDays(-2)
        };

        return patient;
    }
}
