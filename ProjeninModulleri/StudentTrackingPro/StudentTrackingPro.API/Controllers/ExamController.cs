using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentTrackingPro.API.Models;

namespace StudentTrackingPro.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ExamController : ControllerBase
    {
        private readonly AppDbContext _context;

        // Bağımlılık Enjeksiyonu (Dependency Injection)
        public ExamController(AppDbContext context)
        {
            _context = context;
        }

        // GET: api/Exam
        [HttpGet]
        public async Task<IActionResult> GetExams()
        {
            try
            {
                var exams = await _context.Exams
                    .AsNoTracking()
                    .OrderByDescending(e => e.ExamDate)
                    .Select(e => new
                    {
                        Id = e.Id ?? 0,
                        Name = e.Name ?? string.Empty,
                        NumberOfQuestion = e.NumberOfQuestion ?? 0,
                        e.ExamDate
                    })
                    .ToListAsync();

                return Ok(exams);
            }
            catch (Exception)
            {
                return BadRequest("Sınavlar listelenirken bir hata oluştu.");
            }
        }

        // POST: api/Exam
        [HttpPost]
        public async Task<IActionResult> AddExam([FromBody] Exam exam)
        {
            try
            {

               await _context.Exams.AddAsync(exam);//Dışarıdan gelen exam nesnesini veri tabanına eklemek için önce AddAsync() metodu ile bağlama (context) dahil etmeliyiz.

                await _context.SaveChangesAsync();//Değişiklikleri veri tabanına kaydetmek için SaveChangesAsync() metodu çağrılır.

                return Ok("Sınav başarıyla eklendi.");
            }
            catch (Exception)
            {
                return BadRequest("Sınav eklenirken bir hata oluştu.");
            }
        }
    }
}
