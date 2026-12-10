using System.Net.Http.Json;
using System.Text.Json;

namespace PetFlow.Blazor.Services
{
    public class Cid10Service : ICid10Service
    {
        private readonly HttpClient _httpClient;
        private static List<Cid10Result>? _cachedCids;

        public Cid10Service(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<List<Cid10Result>> SearchAsync(string query)
        {
            if (string.IsNullOrWhiteSpace(query) || query.Length < 2)
                return new List<Cid10Result>();

            // Load CIDs if not cached
            if (_cachedCids == null)
            {
                await LoadCidsAsync();
            }

            if (_cachedCids == null)
                return new List<Cid10Result>();

            query = query.ToLower().Trim();

            // Improved search: prioritize exact code matches, then description matches
            var results = _cachedCids
                .Select(c => new
                {
                    Cid = c,
                    CodeMatch = c.Code.ToLower().Contains(query),
                    DescMatch = c.Description.ToLower().Contains(query),
                    ExactCodeMatch = c.Code.ToLower() == query,
                    StartsWithCode = c.Code.ToLower().StartsWith(query),
                    StartsWithDesc = c.Description.ToLower().StartsWith(query)
                })
                .Where(x => x.CodeMatch || x.DescMatch)
                .OrderByDescending(x => x.ExactCodeMatch)
                .ThenByDescending(x => x.StartsWithCode)
                .ThenByDescending(x => x.StartsWithDesc)
                .ThenByDescending(x => x.CodeMatch)
                .ThenBy(x => x.Cid.Code)
                .Select(x => x.Cid)
                .Take(50) // Increased from 20 to 50
                .ToList();

            return results;
        }

        private async Task LoadCidsAsync()
        {
            try
            {
                // Using the specific CID-10 API provided
                var response = await _httpClient.GetAsync("https://cid10.cpp-ti.com.br/api");

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    
                    // The new API returns { "data": [ ... ] }
                    // We need to handle case-insensitive property matching for the JSON
                    var options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    };

                    var apiResponse = JsonSerializer.Deserialize<Cid10ApiResponse>(content, options);
                    
                    if (apiResponse?.Data != null)
                    {
                        _cachedCids = apiResponse.Data
                            .Select(i => new Cid10Result 
                            { 
                                Code = i.Codigo, 
                                Description = i.Nome 
                            })
                            .ToList();
                    }
                    else
                    {
                         _cachedCids = GetCommonCids();
                    }
                }
                else
                {
                    // Fallback: Use hardcoded common CIDs
                    _cachedCids = GetCommonCids();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading CIDs: {ex.Message}");
                // Fallback: Use hardcoded common CIDs
                _cachedCids = GetCommonCids();
            }
        }

        // Helper classes for the external API response
        private class Cid10ApiResponse
        {
            public List<Cid10Item> Data { get; set; } = new();
        }

        private class Cid10Item
        {
            public string Codigo { get; set; } = string.Empty;
            public string Nome { get; set; } = string.Empty;
        }

        private List<Cid10Result> GetCommonCids()
        {
            // Comprehensive list of common CIDs for physiotherapy and pilates
            return new List<Cid10Result>
            {
                // Coluna e Costas
                new() { Code = "M54.5", Description = "Dor lombar baixa" },
                new() { Code = "M54.4", Description = "Lumbago com ciática" },
                new() { Code = "M54.3", Description = "Ciática" },
                new() { Code = "M54.2", Description = "Cervicalgia" },
                new() { Code = "M54.1", Description = "Radiculopatia" },
                new() { Code = "M51.1", Description = "Transtornos de discos lombares com radiculopatia" },
                new() { Code = "M51.2", Description = "Outros deslocamentos de disco intervertebral especificados" },
                new() { Code = "M51.3", Description = "Outras degenerações de disco intervertebral especificadas" },
                new() { Code = "M50.0", Description = "Transtorno de disco cervical com mielopatia" },
                new() { Code = "M50.1", Description = "Transtorno de disco cervical com radiculopatia" },
                new() { Code = "M53.0", Description = "Síndrome cervicocraniana" },
                new() { Code = "M53.1", Description = "Síndrome cervicobraquial" },
                new() { Code = "M47.2", Description = "Outras espondiloartroses" },
                new() { Code = "M48.0", Description = "Estenose da coluna vertebral" },
                new() { Code = "M43.1", Description = "Espondilolistese" },
                
                // Articulações
                new() { Code = "M25.5", Description = "Dor articular" },
                new() { Code = "M19.9", Description = "Artrose não especificada" },
                new() { Code = "M17.0", Description = "Gonartrose primária bilateral" },
                new() { Code = "M17.1", Description = "Outras gonartroses primárias" },
                new() { Code = "M16.0", Description = "Coxartrose primária bilateral" },
                new() { Code = "M16.1", Description = "Outras coxartroses primárias" },
                new() { Code = "M15.0", Description = "Poliartrose primária generalizada" },
                new() { Code = "M18.0", Description = "Rizartrose bilateral" },
                
                // Ombro
                new() { Code = "M75.1", Description = "Síndrome do manguito rotador" },
                new() { Code = "M75.0", Description = "Capsulite adesiva do ombro (ombro congelado)" },
                new() { Code = "M75.2", Description = "Tendinite bicipital" },
                new() { Code = "M75.3", Description = "Tendinite calcificante do ombro" },
                new() { Code = "M75.4", Description = "Síndrome de colisão do ombro" },
                new() { Code = "M75.5", Description = "Bursite do ombro" },
                
                // Joelho
                new() { Code = "M23.2", Description = "Transtorno de menisco devido à ruptura ou lesão antiga" },
                new() { Code = "M23.3", Description = "Outros transtornos dos meniscos" },
                new() { Code = "M22.0", Description = "Luxação recidivante da rótula" },
                new() { Code = "M22.4", Description = "Condromalácia da rótula" },
                new() { Code = "M70.5", Description = "Outras bursites do joelho" },
                
                // Tendões e Músculos
                new() { Code = "M79.1", Description = "Mialgia" },
                new() { Code = "M79.3", Description = "Paniculite não especificada" },
                new() { Code = "M62.8", Description = "Outros transtornos musculares especificados" },
                new() { Code = "M62.4", Description = "Contratura muscular" },
                new() { Code = "M65.9", Description = "Sinovite e tenossinovite não especificadas" },
                new() { Code = "M65.8", Description = "Outras sinovites e tenossinovites" },
                new() { Code = "M77.9", Description = "Entesopatia não especificada" },
                new() { Code = "M77.0", Description = "Epicondilite medial" },
                new() { Code = "M77.1", Description = "Epicondilite lateral (cotovelo de tenista)" },
                new() { Code = "M76.6", Description = "Tendinite aquiliana" },
                new() { Code = "M76.7", Description = "Tendinite do tendão patelar" },
                
                // Pé e Tornozelo
                new() { Code = "M77.3", Description = "Esporão do calcâneo" },
                new() { Code = "M72.2", Description = "Fibromatose plantar (Contratura de Dupuytren do pé)" },
                new() { Code = "M21.6", Description = "Outras deformidades adquiridas do tornozelo e do pé" },
                new() { Code = "M20.1", Description = "Hallux valgus (adquirido)" },
                
                // Mão e Punho
                new() { Code = "G56.0", Description = "Síndrome do túnel do carpo" },
                new() { Code = "M72.0", Description = "Fibromatose da fáscia palmar (Contratura de Dupuytren)" },
                new() { Code = "M65.4", Description = "Tenossinovite estilóide radial (De Quervain)" },
                
                // Bursites
                new() { Code = "M70.6", Description = "Bursite trocantérica" },
                new() { Code = "M70.4", Description = "Bursite pré-patelar" },
                new() { Code = "M70.3", Description = "Outras bursites do cotovelo" },
                
                // Fraturas e Lesões
                new() { Code = "S93.4", Description = "Entorse e distensão do tornozelo" },
                new() { Code = "S83.5", Description = "Entorse e distensão do joelho" },
                new() { Code = "S43.4", Description = "Entorse e distensão do ombro" },
                new() { Code = "S63.5", Description = "Entorse e distensão do punho" },
                new() { Code = "S13.4", Description = "Entorse e distensão do pescoço" },
                new() { Code = "S73.1", Description = "Entorse e distensão do quadril" },
                
                // Postura e Disfunções
                new() { Code = "M99.0", Description = "Disfunção segmentar e somática" },
                new() { Code = "M40.0", Description = "Cifose postural" },
                new() { Code = "M41.0", Description = "Escoliose idiopática infantil" },
                new() { Code = "M41.1", Description = "Escoliose idiopática juvenil" },
                new() { Code = "M41.2", Description = "Outras escolioses idiopáticas" },
                
                // Condições Crônicas Comuns
                new() { Code = "I10", Description = "Hipertensão essencial (primária)" },
                new() { Code = "E11", Description = "Diabetes mellitus não-insulino-dependente" },
                new() { Code = "E66.0", Description = "Obesidade devida a excesso de calorias" },
                new() { Code = "E66.9", Description = "Obesidade não especificada" },
                
                // Saúde Mental
                new() { Code = "F41.1", Description = "Ansiedade generalizada" },
                new() { Code = "F32.0", Description = "Episódio depressivo leve" },
                new() { Code = "F32.1", Description = "Episódio depressivo moderado" },
                
                // Neurológicas
                new() { Code = "G54.0", Description = "Transtornos do plexo braquial" },
                new() { Code = "G57.0", Description = "Lesão do nervo ciático" },
                new() { Code = "G57.3", Description = "Lesão do nervo fibular lateral" },
                new() { Code = "G58.0", Description = "Neuropatia intercostal" },
                
                // Pós-Operatório
                new() { Code = "Z47.1", Description = "Cuidados posteriores à artroplastia do quadril" },
                new() { Code = "Z47.2", Description = "Cuidados posteriores à artroplastia do joelho" },
                new() { Code = "Z96.6", Description = "Presença de implantes de articulações ortopédicas" },
            };
        }
    }
}
