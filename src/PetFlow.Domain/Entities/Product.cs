using System.ComponentModel.DataAnnotations;

namespace PetFlow.Domain.Entities
{
    /// <summary>
    /// Produto comercializado no estúdio com controle enxuto de estoque (FIN-06).
    /// </summary>
    public class Product
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public Guid TenantId { get; set; }

        [Required]
        [MaxLength(120)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(60)]
        public string Category { get; set; } = "Acessórios";

        [Range(0, 999999.99)]
        public decimal SalePrice { get; set; }

        [Range(0, 999999.99)]
        public decimal CostPrice { get; set; }

        public int StockQuantity { get; set; } = 0;

        public int MinStockAlert { get; set; } = 3;

        public bool Active { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
