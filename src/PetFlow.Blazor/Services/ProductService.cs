using System.Net.Http.Json;
using PetFlow.Shared.DTOs.Products;

namespace PetFlow.Blazor.Services
{
    public interface IProductService
    {
        Task<List<ProductDto>> GetAllAsync(bool includeInactive = false);
        Task<ProductDto> CreateAsync(CreateProductDto dto);
        Task UpdateAsync(UpdateProductDto dto);
        Task AdjustStockAsync(Guid id, int delta);
        Task ToggleAsync(Guid id);
        Task DeleteAsync(Guid id);
        Task<QuickSaleResultDto> QuickSaleAsync(QuickSaleRequestDto request);
    }

    public class ProductService : IProductService
    {
        private readonly HttpClient _http;

        public ProductService(HttpClient http)
        {
            _http = http;
        }

        public async Task<List<ProductDto>> GetAllAsync(bool includeInactive = false)
        {
            var url = includeInactive ? "api/products?includeInactive=true" : "api/products";
            return await _http.GetFromJsonAsync<List<ProductDto>>(url) ?? new();
        }

        public async Task<ProductDto> CreateAsync(CreateProductDto dto)
        {
            var res = await _http.PostAsJsonAsync("api/products", dto);
            if (!res.IsSuccessStatusCode) throw new Exception((await res.Content.ReadAsStringAsync()).Trim('"'));
            return (await res.Content.ReadFromJsonAsync<ProductDto>())!;
        }

        public async Task UpdateAsync(UpdateProductDto dto)
        {
            var res = await _http.PutAsJsonAsync($"api/products/{dto.Id}", dto);
            if (!res.IsSuccessStatusCode) throw new Exception((await res.Content.ReadAsStringAsync()).Trim('"'));
        }

        public async Task AdjustStockAsync(Guid id, int delta)
        {
            var res = await _http.PatchAsJsonAsync($"api/products/{id}/adjust-stock", new AdjustStockDto { Delta = delta });
            if (!res.IsSuccessStatusCode) throw new Exception((await res.Content.ReadAsStringAsync()).Trim('"'));
        }

        public async Task ToggleAsync(Guid id)
        {
            var res = await _http.PatchAsync($"api/products/{id}/toggle", null);
            if (!res.IsSuccessStatusCode) throw new Exception((await res.Content.ReadAsStringAsync()).Trim('"'));
        }

        public async Task DeleteAsync(Guid id)
        {
            var res = await _http.DeleteAsync($"api/products/{id}");
            if (!res.IsSuccessStatusCode) throw new Exception((await res.Content.ReadAsStringAsync()).Trim('"'));
        }

        public async Task<QuickSaleResultDto> QuickSaleAsync(QuickSaleRequestDto request)
        {
            var res = await _http.PostAsJsonAsync("api/products/quick-sale", request);
            if (!res.IsSuccessStatusCode) throw new Exception((await res.Content.ReadAsStringAsync()).Trim('"'));
            return (await res.Content.ReadFromJsonAsync<QuickSaleResultDto>())!;
        }
    }
}
