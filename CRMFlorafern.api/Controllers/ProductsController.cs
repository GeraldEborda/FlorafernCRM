using CRMFlorafern.api.Auditing;
using CRMFlorafern.api.Security;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Controllers
{
    /// <summary>
    /// The shop's product catalog. Everyone can list products (New Sale needs them); Owner and Manager
    /// can add, edit and (de)activate them. Requests use DTOs, never the entity, so a client cannot
    /// choose the shop (TenantId) or other server-controlled fields.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [SessionAuth(UserRole.Owner, UserRole.Manager, UserRole.Florist)]
    public class ProductsController : ControllerBase
    {
        private readonly TenantDbContext _context;
        private readonly AuditLogger _audit;

        public ProductsController(TenantDbContext context, AuditLogger audit)
        {
            _context = context;
            _audit = audit;
        }

        [HttpGet]
        public async Task<ActionResult<List<ProductDto>>> GetProducts()
        {
            return await _context.Products
                .AsNoTracking()
                .OrderBy(p => p.ProductName)
                .Select(p => ToDto(p))
                .ToListAsync();
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<ProductDto>> GetProduct(int id)
        {
            var product = await _context.Products
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.ProductId == id);

            if (product == null)
                return NotFound(new { message = "Product not found." });

            return ToDto(product);
        }

        [HttpPost]
        [SessionAuth(UserRole.Owner, UserRole.Manager)]   // Florists cannot add products
        public async Task<ActionResult<ProductDto>> CreateProduct([FromBody] SaveProductRequest request)
        {
            if (Validate(request) is string error)
                return BadRequest(new { message = error });

            string code = request.ProductCode.Trim().ToUpperInvariant();

            // Codes are unique within the shop (the tenant filter limits this to the current shop).
            if (await _context.Products.AnyAsync(p => p.ProductCode == code))
                return Conflict(new { message = $"The product code \"{code}\" is already used." });

            var product = new Product
            {
                ProductCode = code,
                ProductName = request.ProductName.Trim(),
                UnitPrice = request.UnitPrice,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            await _audit.LogAsync(AuditActions.ProductCreated,
                $"Added {product.ProductCode} {product.ProductName} at ₱{product.UnitPrice:N2}.", "Product", product.ProductId);

            return CreatedAtAction(nameof(GetProduct), new { id = product.ProductId }, ToDto(product));
        }

        /// <summary>Price changes only affect new sales; past sales keep the price they were sold at.</summary>
        [HttpPut("{id:int}")]
        [SessionAuth(UserRole.Owner, UserRole.Manager)]
        public async Task<ActionResult<ProductDto>> UpdateProduct(int id, [FromBody] SaveProductRequest request)
        {
            if (Validate(request) is string error)
                return BadRequest(new { message = error });

            var product = await _context.Products.FirstOrDefaultAsync(p => p.ProductId == id);
            if (product == null)
                return NotFound(new { message = "Product not found." });

            string code = request.ProductCode.Trim().ToUpperInvariant();

            if (await _context.Products.AnyAsync(p => p.ProductCode == code && p.ProductId != id))
                return Conflict(new { message = $"The product code \"{code}\" is already used." });

            var before = (product.ProductCode, product.ProductName, product.UnitPrice);

            product.ProductCode = code;
            product.ProductName = request.ProductName.Trim();
            product.UnitPrice = request.UnitPrice;

            await _context.SaveChangesAsync();

            // A price change gets its own entry (old → new); other edits are "Product edited".
            if (before.UnitPrice != product.UnitPrice)
            {
                await _audit.LogAsync(AuditActions.ProductPriceChanged,
                    $"{product.ProductCode} {product.ProductName}: ₱{before.UnitPrice:N2} → ₱{product.UnitPrice:N2}.", "Product", id);
            }

            if (before.ProductCode != product.ProductCode || before.ProductName != product.ProductName)
            {
                await _audit.LogAsync(AuditActions.ProductUpdated,
                    $"Edited {before.ProductCode} {before.ProductName} → {product.ProductCode} {product.ProductName}.",
                    "Product", id);
            }

            return Ok(ToDto(product));
        }

        /// <summary>Inactive products are hidden from New Sale but kept for past sales and reports.</summary>
        [HttpPut("{id:int}/status")]
        [SessionAuth(UserRole.Owner, UserRole.Manager)]
        public async Task<ActionResult<ProductDto>> SetStatus(int id, [FromBody] SetProductStatusRequest request)
        {
            var product = await _context.Products.FirstOrDefaultAsync(p => p.ProductId == id);
            if (product == null)
                return NotFound(new { message = "Product not found." });

            product.IsActive = request.IsActive;
            await _context.SaveChangesAsync();

            return Ok(ToDto(product));
        }

        private static string? Validate(SaveProductRequest? r)
        {
            if (r == null || string.IsNullOrWhiteSpace(r.ProductCode))
                return "Product code is required.";

            if (r.ProductCode.Trim().Length > 50)
                return "Product code must be 50 characters or fewer.";

            if (string.IsNullOrWhiteSpace(r.ProductName))
                return "Product name is required.";

            if (r.ProductName.Trim().Length > 200)
                return "Product name must be 200 characters or fewer.";

            if (r.UnitPrice < 0)
                return "Unit price cannot be negative.";

            if (r.UnitPrice > 1_000_000m)
                return "Unit price looks too high. Please check it.";

            return null;
        }

        private static ProductDto ToDto(Product p) => new()
        {
            ProductId = p.ProductId,
            ProductCode = p.ProductCode,
            ProductName = p.ProductName,
            UnitPrice = p.UnitPrice,
            IsActive = p.IsActive
        };
    }
}
