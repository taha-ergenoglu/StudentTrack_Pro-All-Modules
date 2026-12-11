using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentTrackingPro.API.Models;

namespace StudentTrackingPro.API.Controllers
{
    public sealed class OmrFormSubmitDto
    {
        public int ExamId { get; set; }
        public int? StudentId { get; set; }
        public int? InstitutionId { get; set; }
        public string? StudentNo { get; set; }
        public string? NameSurname { get; set; }
        public string? BookletType { get; set; }
        public string? MarkedAnswer { get; set; }
    }

    [Route("api/[controller]")]
    [ApiController]
    public class OMRFormController : ControllerBase
    {
        private readonly AppDbContext _context;

        public OMRFormController(AppDbContext context)
        {
            _context = context;
        }

        // POST: api/OMRForm
        [HttpPost]
        public async Task<IActionResult> SaveOMRForm([FromBody] OmrFormSubmitDto? request)
        {
            if (request == null || request.ExamId <= 0)
            {
                return BadRequest("Geçerli bir ExamId değeri zorunludur.");
            }

            try
            {
                int resolvedStudentId = 0;

                if (request.StudentId is > 0)
                {
                    resolvedStudentId = request.StudentId.Value;
                }
                else
                {
                    string normalizedStudentNo = request.StudentNo?.Trim() ?? string.Empty;
                    if (request.InstitutionId is not > 0 || string.IsNullOrWhiteSpace(normalizedStudentNo))
                    {
                        return BadRequest("Geçerli StudentId veya (InstitutionId + StudentNo) bilgileri zorunludur.");
                    }

                    int institutionId = request.InstitutionId.Value;

                    Student? existingStudent = await _context.Students
                        .FirstOrDefaultAsync(s => s.InstitutionId == institutionId && s.StudentNo == normalizedStudentNo);

                    if (existingStudent != null)
                    {
                        resolvedStudentId = existingStudent.Id;
                    }
                    else
                    {
                        bool institutionExists = await _context.Institutions.AnyAsync(i => i.Id == institutionId);
                        if (!institutionExists)
                        {
                            return BadRequest($"ID={institutionId} olan kurum bulunamadı.");
                        }

                        var newStudent = new Student
                        {
                            InstitutionId = institutionId,
                            StudentNo = normalizedStudentNo,
                            NameSurname = string.IsNullOrWhiteSpace(request.NameSurname)
                                ? $"Öğrenci {normalizedStudentNo}"
                                : request.NameSurname.Trim()
                        };

                        await _context.Students.AddAsync(newStudent);
                        await _context.SaveChangesAsync();
                        resolvedStudentId = newStudent.Id;
                    }
                }

                var existingForm = await _context.OMRForms
                    .FirstOrDefaultAsync(f => f.ExamId == request.ExamId && f.StudentId == resolvedStudentId);

                if (existingForm != null)
                {
                    existingForm.BookletType = request.BookletType;
                    existingForm.MarkedAnswer = request.MarkedAnswer;

                    await _context.SaveChangesAsync();
                    return Ok(existingForm);
                }

                var newForm = new OMRForm
                {
                    ExamId = request.ExamId,
                    StudentId = resolvedStudentId,
                    BookletType = request.BookletType,
                    MarkedAnswer = request.MarkedAnswer
                };

                await _context.OMRForms.AddAsync(newForm);
                await _context.SaveChangesAsync();

                return Ok(newForm);
            }
            catch (Exception)
            {
                return BadRequest("Optik form kaydedilirken bir hata oluştu.");
            }
        }
    }
}
