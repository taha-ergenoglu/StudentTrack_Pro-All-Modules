using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentTrackingPro.API.Models;

namespace StudentTrackingPro.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class StudentController : ControllerBase
    {
        private readonly AppDbContext _context;

        // Veri tabanı bağlamının (Context) içeri aktarılması
        public StudentController(AppDbContext context)
        {
            _context = context;
        }


        // POST: api/Student
        [HttpPost]
        public async Task<IActionResult> AddStudent([FromBody] Student student)
        {

            try
            {
                bool requestExists = await _context.Students.AnyAsync(s => s.StudentNo == student.StudentNo && s.InstitutionId == student.InstitutionId);//s => s.StudentNo (azure) yapısı ile öğrenci numarasını kontrol ediyoruz ve s.InstitutionId (azure) ile kurum kimliğini kontrol ediyoruz. Bu sayede aynı kurumda aynı öğrenci numarasına sahip bir öğrencinin var olup olmadığını kontrol edebiliriz.
                if (requestExists)
                {
                    return BadRequest("Öğrenci zaten mevcut.");
                }
                else //Çakışma yok
                {
                    await _context.Students.AddAsync(student);
                    await _context.SaveChangesAsync();
                    return Ok(student);
                }
            }
            catch (Exception)
            {
                return BadRequest();
            }
        }


        [HttpGet("institution/{institutionId}")]
        public async Task<IActionResult> GetStudentsByInstitution(int institutionId)
        {
            try
            {
                List<Student> students = await _context.Students
                    .Where(s => s.InstitutionId == institutionId)
                    .ToListAsync();

                return Ok(students);
            }
            catch (Exception)
            {
                return BadRequest();
            }
        }
    }
}
