using CRMFlorafern.api.Security;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [SessionAuth(UserRole.Owner, UserRole.Manager, UserRole.Florist)]
    public class ProductsController : ControllerBase
    {
        private readonly CrmDbContext _context;

        public ProductsController(CrmDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<Product>>> GetProducts()
        {
            return await _context.Products
                .OrderBy(p => p.ProductName)
                .ToListAsync();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<Product>> GetProduct(int id)
        {
            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.ProductId == id);

            if (product == null)
                return NotFound();

            return product;
        }

        [HttpPost]
        [SessionAuth(UserRole.Owner, UserRole.Manager)]   // Florists cannot add products
        public async Task<ActionResult<Product>> CreateProduct(
            Product product)
        {
            if (string.IsNullOrWhiteSpace(product.ProductCode))
                return BadRequest("Product code is required.");

            if (string.IsNullOrWhiteSpace(product.ProductName))
                return BadRequest("Product name is required.");

            if (product.UnitPrice < 0)
                return BadRequest("Unit price cannot be negative.");

            bool codeExists = await _context.Products
                .AnyAsync(p =>
                    p.ProductCode == product.ProductCode);

            if (codeExists)
                return Conflict("Product code already exists.");

            product.ProductId = 0;
            product.CreatedAt = DateTime.UtcNow;

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(GetProduct),
                new { id = product.ProductId },
                product);
        }
    }
}