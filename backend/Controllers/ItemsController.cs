using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OktaAuthTest.Api.Models;

namespace OktaAuthTest.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ItemsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public ItemsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: api/items
        // Available to any authenticated user
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Item>>> GetItems()
        {
            return await _context.Items.OrderBy(i => i.Id).ToListAsync();
        }

        // GET: api/items/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Item>> GetItem(int id)
        {
            var item = await _context.Items.FindAsync(id);
            if (item == null)
            {
                return NotFound(new { message = "Item not found." });
            }
            return item;
        }

        // POST: api/items
        // Restricted to Admin role
        [Authorize(Roles = "Admin")]
        [HttpPost]
        public async Task<ActionResult<Item>> PostItem([FromBody] ItemUpsertDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                return BadRequest(new { message = "Item name is required." });
            }

            if (dto.Price <= 0)
            {
                return BadRequest(new { message = "Price must be greater than zero." });
            }

            var item = new Item
            {
                Name = dto.Name,
                Description = dto.Description ?? string.Empty,
                Price = dto.Price,
                CreatedAt = DateTime.UtcNow
            };

            _context.Items.Add(item);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetItem), new { id = item.Id }, item);
        }

        // PUT: api/items/5
        // Restricted to Admin role
        [Authorize(Roles = "Admin")]
        [HttpPut("{id}")]
        public async Task<IActionResult> PutItem(int id, [FromBody] ItemUpsertDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                return BadRequest(new { message = "Item name is required." });
            }

            if (dto.Price <= 0)
            {
                return BadRequest(new { message = "Price must be greater than zero." });
            }

            var item = await _context.Items.FindAsync(id);
            if (item == null)
            {
                return NotFound(new { message = "Item not found." });
            }

            item.Name = dto.Name;
            item.Description = dto.Description ?? string.Empty;
            item.Price = dto.Price;

            _context.Entry(item).State = EntityState.Modified;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!ItemExists(id))
                {
                    return NotFound(new { message = "Item not found." });
                }
                else
                {
                    throw;
                }
            }

            return Ok(item);
        }

        // DELETE: api/items/5
        // Restricted to Admin role
        [Authorize(Roles = "Admin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteItem(int id)
        {
            var item = await _context.Items.FindAsync(id);
            if (item == null)
            {
                return NotFound(new { message = "Item not found." });
            }

            _context.Items.Remove(item);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Item deleted successfully." });
        }

        private bool ItemExists(int id)
        {
            return _context.Items.Any(e => e.Id == id);
        }
    }

    public class ItemUpsertDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal Price { get; set; }
    }
}
