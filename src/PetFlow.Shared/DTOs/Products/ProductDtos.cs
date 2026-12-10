using System.ComponentModel.DataAnnotations;

namespace PetFlow.Shared.DTOs.Products
{
    public class ProductDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = "Acessórios";
        public decimal SalePrice { get; set; }
        public decimal CostPrice { get; set; }
        public int StockQuantity { get; set; }
        public int MinStockAlert { get; set; }
        public bool Active { get; set; }
        public bool IsLowStock => Active && StockQuantity <= MinStockAlert;
        public DateTime CreatedAt { get; set; }
    }

    public class CreateProductDto
    {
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
    }

    public class UpdateProductDto : CreateProductDto
    {
        public Guid Id { get; set; }
        public bool Active { get; set; } = true;
    }

    public class AdjustStockDto
    {
        public int Delta { get; set; }
    }

    public class QuickSaleItemDto
    {
        public string Category { get; set; } = "Product"; // "Product" ou "SingleService"
        public Guid? ProductId { get; set; }
        public string Description { get; set; } = string.Empty;
        public int Quantity { get; set; } = 1;
        public decimal UnitPrice { get; set; }
        public decimal Subtotal => Quantity * UnitPrice;
    }

    public class QuickSaleRequestDto
    {
        [Required]
        public Guid PatientId { get; set; }
        public List<QuickSaleItemDto> Items { get; set; } = new();
        public bool MarkAsPaid { get; set; } = true;
        public string? PaymentMethod { get; set; } = "PIX";
        public DateTime? DueDate { get; set; }
        public string? Notes { get; set; }
    }

    public class QuickSaleResultDto
    {
        public int CreatedPaymentsCount { get; set; }
        public decimal TotalAmount { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
