using Microsoft.AspNetCore.Mvc;
using DAL;
using Domain;
using Microsoft.EntityFrameworkCore;
using BuyMyHouse.Services;

namespace BuyMyHouse.Controllers
{
    [Route("api/houses")]
    [ApiController]
    public class HouseController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IBlobStorageService _blobStorageService;

        public HouseController(ApplicationDbContext context, IBlobStorageService blobStorageService)
        {
            _context = context;
            _blobStorageService = blobStorageService;
        }

        // GET: api/houses
        [HttpGet]
        public async Task<ActionResult<IEnumerable<House>>> GetHouses()
        {
            return await _context.Houses.Where(h => h.IsAvailable).ToListAsync();
        }

        // GET: api/houses/all
        [HttpGet("all")]
        public async Task<ActionResult<IEnumerable<House>>> GetAllHouses()
        {
            return await _context.Houses.ToListAsync();
        }

        // GET: api/houses/5
        [HttpGet("{id}")]
        public async Task<ActionResult<House>> GetHouse(int id)
        {
            var house = await _context.Houses.FindAsync(id);
            if (house == null)
                return NotFound();
            return house;
        }

        // POST: api/houses
        [HttpPost]
        public async Task<ActionResult<House>> PostHouse(House house)
        {
            house.ListedDate = DateTime.UtcNow;
            _context.Houses.Add(house);
            await _context.SaveChangesAsync();
            return CreatedAtAction(nameof(GetHouse), new { id = house.HouseId }, house);
        }

        // PUT: api/houses/5
        [HttpPut("{id}")]
        public async Task<IActionResult> PutHouse(int id, House house)
        {
            if (id != house.HouseId)
                return BadRequest();

            _context.Entry(house).State = EntityState.Modified;
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!await _context.Houses.AnyAsync(h => h.HouseId == id))
                    return NotFound();
                throw;
            }
            return NoContent();
        }

        // DELETE: api/houses/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteHouse(int id)
        {
            var house = await _context.Houses.FindAsync(id);
            if (house == null)
                return NotFound();

            if (!string.IsNullOrEmpty(house.ImageUrl))
                await _blobStorageService.DeleteImageAsync(house.ImageUrl);

            _context.Houses.Remove(house);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        // POST: api/houses/5/image
        [HttpPost("{id}/image")]
        public async Task<ActionResult<House>> UploadHouseImage(int id, IFormFile image)
        {
            var house = await _context.Houses.FindAsync(id);
            if (house == null)
                return NotFound();

            if (image == null || image.Length == 0)
                return BadRequest("No image file provided.");

            // Delete old image if exists
            if (!string.IsNullOrEmpty(house.ImageUrl))
                await _blobStorageService.DeleteImageAsync(house.ImageUrl);

            using var stream = image.OpenReadStream();
            house.ImageUrl = await _blobStorageService.UploadImageAsync(stream, image.FileName, image.ContentType);
            await _context.SaveChangesAsync();

            return Ok(house);
        }
    }
}
