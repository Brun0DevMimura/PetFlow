using System.Net.Http.Json;

namespace PetFlow.Blazor.Services
{
    public class ViaCepResponse
    {
        public string? cep { get; set; }
        public string? logradouro { get; set; }
        public string? complemento { get; set; }
        public string? bairro { get; set; }
        public string? localidade { get; set; }
        public string? uf { get; set; }
        public bool erro { get; set; }
    }

    public interface ICepService
    {
        Task<ViaCepResponse?> BuscarCep(string cep);
    }

    public class CepService : ICepService
    {
        private readonly HttpClient _httpClient;

        public CepService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<ViaCepResponse?> BuscarCep(string cep)
        {
            try
            {
                // Remove formatação do CEP
                var cepLimpo = cep.Replace("-", "").Replace(".", "").Trim();
                
                if (cepLimpo.Length != 8 || !cepLimpo.All(char.IsDigit))
                {
                    return null;
                }

                var response = await _httpClient.GetFromJsonAsync<ViaCepResponse>(
                    $"https://viacep.com.br/ws/{cepLimpo}/json/"
                );

                if (response?.erro == true)
                {
                    return null;
                }

                return response;
            }
            catch
            {
                return null;
            }
        }
    }
}
