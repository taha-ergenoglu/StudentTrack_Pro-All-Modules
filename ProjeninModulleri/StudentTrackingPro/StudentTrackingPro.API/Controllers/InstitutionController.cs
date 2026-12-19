using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentTrackingPro.API.Models;

namespace StudentTrackingPro.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class InstitutionController : ControllerBase
    {
        private readonly AppDbContext _context;

        // Veri tabanı bağlamının (Context) içeri aktarılması
        public InstitutionController(AppDbContext context)
        {
            _context = context;
        }

        // GET: api/Institution
        [HttpGet]
        public async Task<IActionResult> GetInstitutions()
        {
            // Taha Bey, sistemdeki tüm kurumları çekip listeleyecek olan algoritma ve EF Core komutları buraya yazılacak.
            try
            {
                var institutions = await _context.Institutions
                    .AsNoTracking()
                    .Select(i => new { i.Id, i.Name })
                    .ToListAsync();
                return Ok(institutions);// return ifadesi ile institutions listesini JSON formatında döndürür.
            }
            catch (Exception)
            {

                return BadRequest();
            }
            
        }

        // POST: api/Institution
        [HttpPost]
        public async Task<IActionResult> AddInstitution([FromBody] Institution institution)
        {
            // Taha Bey, dışarıdan gelen JSON verisini alıp kurallara göre veri tabanına kaydedecek olan algoritma buraya yazılacak.
            try
            {
                await _context.Institutions.AddAsync(institution);//İstemciden gelen json formatında gelen nesneyi veri tabanına eklemek için önce AddAsync() metodu ile bağlama (context) dahil etmeliyiz.
                await _context.SaveChangesAsync();//Değişiklikleri veri tabanına kaydetmek için SaveChangesAsync() metodu çağrılır.
                return Ok(new { institution.Id, institution.Name });
            }
            catch (Exception)
            {

                return BadRequest();
            }
           
        }
    }
}
