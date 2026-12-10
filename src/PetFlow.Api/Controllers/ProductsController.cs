using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Domain.Enums;
using PetFlow.Shared.DTOs.Products;

namespace PetFlow.Api.Controllers
{
    /// <summary>
    /// FIN-06 & FIN-07: Gestão de Produtos, Controle Enxuto de Estoque e PDV Rápido.
    /// </summary>
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ProductsController : ControllerBase
    {
        private readonly IPetFlowDbContext _context;
        private readonly ICurrentUserService _currentUserService;

        public ProductsController(IPetFlowDbContext context, ICurrentUserService currentUserService)
        {
            _context = context;
            _currentUserService = currentUserService;
        }

        [HttpGet]
        public async Task<ActionResult<List<ProductDto>>> GetAll([FromQuery] bool includeInactive = false)
        {
            var query = _context.Products.AsQueryable();
            if (!includeInactive)
            {
                query = query.Where(p => p.Active);
            }

            var items = await query
                .OrderByDescending(p => p.Active)
                .ThenBy(p => p.Name)
                .Select(p => new ProductDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    Category = p.Category,
                    SalePrice = p.SalePrice,
                    CostPrice = p.CostPrice,
                    StockQuantity = p.StockQuantity,
                    MinStockAlert = p.MinStockAlert,
                    Active = p.Active,
                    CreatedAt = p.CreatedAt
                })
                .ToListAsync();

            return Ok(items);
        }

        [HttpPost]
        public async Task<ActionResult<ProductDto>> Create([FromBody] CreateProductDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var product = new Product
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUserService.TenantId,
                Name = dto.Name.Trim(),
                Category = string.IsNullOrWhiteSpace(dto.Category) ? "Acessórios" : dto.Category.Trim(),
                SalePrice = dto.SalePrice,
                CostPrice = dto.CostPrice,
                StockQuantity = Math.Max(0, dto.StockQuantity),
                MinStockAlert = Math.Max(0, dto.MinStockAlert),
                Active = true,
                CreatedAt = DateTime.UtcNow
            };

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            return Ok(new ProductDto
            {
                Id = product.Id,
                Name = product.Name,
                Category = product.Category,
                SalePrice = product.SalePrice,
                CostPrice = product.CostPrice,
                StockQuantity = product.StockQuantity,
                MinStockAlert = product.MinStockAlert,
                Active = product.Active,
                CreatedAt = product.CreatedAt
            });
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] UpdateProductDto dto)
        {
            if (id != dto.Id) return BadRequest("Identificador do produto não confere.");
            var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == id);
            if (product == null) return NotFound("Produto não encontrado.");

            product.Name = dto.Name.Trim();
            product.Category = string.IsNullOrWhiteSpace(dto.Category) ? "Acessórios" : dto.Category.Trim();
            product.SalePrice = dto.SalePrice;
            product.CostPrice = dto.CostPrice;
            product.StockQuantity = Math.Max(0, dto.StockQuantity);
            product.MinStockAlert = Math.Max(0, dto.MinStockAlert);
            product.Active = dto.Active;

            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpPatch("{id}/adjust-stock")]
        public async Task<ActionResult<object>> AdjustStock(Guid id, [FromBody] AdjustStockDto dto)
        {
            var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == id);
            if (product == null) return NotFound("Produto não encontrado.");

            product.StockQuantity = Math.Max(0, product.StockQuantity + dto.Delta);
            await _context.SaveChangesAsync();
            return Ok(new { product.Id, product.StockQuantity });
        }

        [HttpPatch("{id}/toggle")]
        public async Task<IActionResult> Toggle(Guid id)
        {
            var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == id);
            if (product == null) return NotFound("Produto não encontrado.");

            product.Active = !product.Active;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == id);
            if (product == null) return NotFound("Produto não encontrado.");

            _context.Products.Remove(product);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        /// <summary>
        /// FIN-07: PDV Rápido — registra venda de produtos (com baixa de estoque) e aulas/serviços avulsos.
        /// </summary>
        [HttpPost("quick-sale")]
        public async Task<ActionResult<QuickSaleResultDto>> QuickSale([FromBody] QuickSaleRequestDto request)
        {
            if (request.PatientId == Guid.Empty)
                return BadRequest("Selecione um paciente/aluno para a venda.");
            if (request.Items == null || !request.Items.Any())
                return BadRequest("Adicione ao menos um item ou serviço à venda.");

            var patientExists = await _context.Patients.AnyAsync(p => p.Id == request.PatientId);
            if (!patientExists)
                return NotFound("Paciente não encontrado.");

            var tenantId = _currentUserService.TenantId;
            var dueDate = request.DueDate?.Date ?? DateTime.Today;
            decimal totalAmount = 0;
            int createdCount = 0;

            foreach (var item in request.Items)
            {
                var qty = Math.Max(1, item.Quantity);
                var isProduct = item.Category.Equals("Product", StringComparison.OrdinalIgnoreCase) && item.ProductId.HasValue;
                string description = item.Description;

                if (isProduct)
                {
                    var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == item.ProductId!.Value);
                    if (product == null) return NotFound($"Produto não encontrado ({item.Description}).");
                    if (product.StockQuantity < qty)
                        return BadRequest($"Estoque insuficiente para '{product.Name}' (disponível: {product.StockQuantity}, solicitado: {qty}).");

                    product.StockQuantity -= qty;
                    if (string.IsNullOrWhiteSpace(description))
                    {
                        description = qty > 1 ? $"{product.Name} (x{qty})" : product.Name;
                    }
                }
                else if (string.IsNullOrWhiteSpace(description))
                {
                    description = "Aula / Serviço Avulso";
                }

                var lineAmount = Math.Max(0, item.UnitPrice * qty);
                totalAmount += lineAmount;

                var payment = new Payment
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PatientId = request.PatientId,
                    ProductId = isProduct ? item.ProductId : null,
                    Quantity = qty,
                    Category = isProduct ? PaymentCategory.Product : PaymentCategory.SingleService,
                    Description = description,
                    Amount = lineAmount,
                    DueDate = dueDate,
                    Status = request.MarkAsPaid ? PaymentStatus.Paid : PaymentStatus.Pending,
                    PaidAt = request.MarkAsPaid ? DateTime.UtcNow : null,
                    PaymentMethod = request.MarkAsPaid ? (request.PaymentMethod ?? "PIX") : null,
                    Notes = request.Notes
                };

                _context.Payments.Add(payment);
                createdCount++;
            }

            await _context.SaveChangesAsync();

            return Ok(new QuickSaleResultDto
            {
                CreatedPaymentsCount = createdCount,
                TotalAmount = totalAmount,
                Message = request.MarkAsPaid
                    ? $"Venda de R$ {totalAmount:N2} registrada e recebida com sucesso!"
                    : $"Venda de R$ {totalAmount:N2} lançada em Recebimentos Pendentes!"
            });
        }
    }
}
