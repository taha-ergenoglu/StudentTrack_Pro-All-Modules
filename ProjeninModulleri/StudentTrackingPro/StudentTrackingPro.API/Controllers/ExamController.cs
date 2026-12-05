using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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
