using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentTrackingPro.API.Models;

namespace StudentTrackingPro.API.Controllers
{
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
        public async Task<IActionResult> SaveOMRForm([FromBody] OMRForm? omrForm)
        {
            if (omrForm == null || !(omrForm.ExamId > 0 && omrForm.StudentId > 0))
            {
                return BadRequest("Geçerli ExamId ve StudentId değerleri zorunludur.");
            }

            try
            {
                var existingForm = await _context.OMRForms
                    .FirstOrDefaultAsync(f => f.ExamId == omrForm.ExamId && f.StudentId == omrForm.StudentId);

                if (existingForm != null)
                {
                    existingForm.BookletType = omrForm.BookletType;
                    existingForm.MarkedAnswer = omrForm.MarkedAnswer;

                    await _context.SaveChangesAsync();
                    return Ok(existingForm);
                }

                var newForm = new OMRForm
                {
                    ExamId = omrForm.ExamId,
                    StudentId = omrForm.StudentId,
                    BookletType = omrForm.BookletType,
                    MarkedAnswer = omrForm.MarkedAnswer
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
