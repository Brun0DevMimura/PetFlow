using Blazored.LocalStorage;
using System.Net.Http.Json;
using PetFlow.Shared.DTOs.Settings;
using PetFlow.Domain.Enums;

namespace PetFlow.Blazor.Services
{
    public class ClientSettingsService
    {
        private readonly ILocalStorageService _localStorage;
        private readonly HttpClient _http;
        private const string SettingsKey = "app_settings";

        public event Action? OnChange;

        public string PrimaryColor { get; set; } = "#FF4D1C"; 
        public string SecondaryColor { get; set; } = "#10B981"; 
        public string ThemePresetKey { get; set; } = "kinetic";
        public string AppTitle { get; set; } = "PetFlow";
        public string SidebarTitle { get; set; } = "PetFlow";
        public string LogoUrl { get; set; } = "";

        public static readonly IReadOnlyList<StudioPalettePreset> CuratedPalettes = new List<StudioPalettePreset>
        {
            new("kinetic", "1. Titanium Kinetic", "Esportivo & Alta Precisão", "Padrão",
                "#EAECEF", "rgba(17,20,28,0.065)", "#FFFFFF", "#F3F5F8", "rgba(17,20,28,0.08)",
                "#11141C", "#5E6472", "#0E1117", "#171C26", "#F5F7FA", "#FF4D1C", "#10B981", false),
            new("matcha", "2. Matcha & Linho", "Pilates Clássico & Orgânico", "Boutique",
                "#F2EFE9", "rgba(23,35,28,0.06)", "#FCFBF8", "#EAE5DC", "rgba(23,35,28,0.09)",
                "#17231C", "#5F6B63", "#111E17", "#1B2E24", "#F4F7F4", "#2E7D5B", "#D99B52", false),
            new("quartz", "3. Quartzo & Ameixa", "Saúde da Mulher & Gestantes", "Wellness",
                "#F6F0F4", "rgba(36,20,34,0.06)", "#FFFFFF", "#F2E8EE", "rgba(36,20,34,0.08)",
                "#241422", "#6E566B", "#1B101E", "#2B1930", "#FAF5FA", "#C84B82", "#8B5CF6", false),
            new("ocean", "4. Oceano Clínico", "Ortopedia & Reabilitação", "Clínico",
                "#EBF1F6", "rgba(14,27,42,0.06)", "#FFFFFF", "#E3ECF4", "rgba(14,27,42,0.08)",
                "#0E1B2A", "#54667A", "#0A1524", "#13253D", "#F2F7FC", "#0284C7", "#0D9488", false),
            new("terracotta", "5. Terracota & Areia", "Arquitetônico Solar & Acolhedor", "Solar",
                "#F5EFE8", "rgba(38,24,19,0.06)", "#FFFDF9", "#EDE3D7", "rgba(38,24,19,0.09)",
                "#261813", "#735D53", "#211510", "#332018", "#FDF8F3", "#D9532F", "#6B8E4E", false),
            new("iris", "6. Íris & Seda", "Posturologia & Studio Moderno", "Studio",
                "#F0EEF8", "rgba(23,19,43,0.06)", "#FFFFFF", "#E6E2F5", "rgba(23,19,43,0.08)",
                "#17132B", "#605A7A", "#131026", "#211B40", "#F6F5FC", "#5B3DF5", "#F43F5E", false),
            new("obsidian", "7. Obsidian Pro", "Dark Mode Integral Neon", "Dark",
                "#090B10", "rgba(255,255,255,0.05)", "#12151E", "#191D29", "rgba(255,255,255,0.08)",
                "#F3F5FA", "#8A93A6", "#06070B", "#101420", "#FFFFFF", "#7C5CFF", "#12E88C", true),
            new("emerald_noir", "8. Esmeralda & Ouro", "Clínica Prime & Longevidade", "Dark Luxury",
                "#09100D", "rgba(255,255,255,0.045)", "#111B16", "#17261F", "rgba(255,255,255,0.08)",
                "#F2F7F4", "#89A195", "#050907", "#0E1A14", "#FFFFFF", "#10B981", "#EAB308", true)
        };

        public StudioPalettePreset ResolveActivePalette()
        {
            var exactMatch = CuratedPalettes.FirstOrDefault(p =>
                string.Equals(p.Primary, PrimaryColor, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(p.Secondary, SecondaryColor, StringComparison.OrdinalIgnoreCase));

            if (exactMatch != null)
            {
                ThemePresetKey = exactMatch.Key;
                return exactMatch;
            }

            var basePreset = CuratedPalettes.FirstOrDefault(p => p.Key == ThemePresetKey) ?? CuratedPalettes[0];
            return basePreset with
            {
                Key = "custom",
                Label = "Marca Personalizada",
                Primary = string.IsNullOrWhiteSpace(PrimaryColor) ? basePreset.Primary : PrimaryColor,
                Secondary = string.IsNullOrWhiteSpace(SecondaryColor) ? basePreset.Secondary : SecondaryColor
            };
        }

        public void ApplyPalette(string key)
        {
            var preset = CuratedPalettes.FirstOrDefault(p => p.Key == key);
            if (preset == null) return;
            ThemePresetKey = preset.Key;
            PrimaryColor = preset.Primary;
            SecondaryColor = preset.Secondary;
            NotifyStateChanged();
        }

        public void SetCustomColors(string? primary, string? secondary)
        {
            if (!string.IsNullOrWhiteSpace(primary)) PrimaryColor = primary;
            if (!string.IsNullOrWhiteSpace(secondary)) SecondaryColor = secondary;
            NotifyStateChanged();
        }

        public static string HexToRgbString(string? hex, string fallback = "255, 77, 28")
        {
            if (string.IsNullOrWhiteSpace(hex)) return fallback;
            var clean = hex.Trim().TrimStart('#');
            if (clean.Length == 3)
            {
                clean = string.Concat(clean[0], clean[0], clean[1], clean[1], clean[2], clean[2]);
            }
            if (clean.Length != 6) return fallback;
            if (int.TryParse(clean[..2], System.Globalization.NumberStyles.HexNumber, null, out var r) &&
                int.TryParse(clean.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, null, out var g) &&
                int.TryParse(clean.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, null, out var b))
            {
                return $"{r}, {g}, {b}";
            }
            return fallback;
        }
        public string? Nickname { get; set; }
        public string? FullName { get; set; }
        public string? Email { get; set; }
        public BusinessType BusinessType { get; set; } = BusinessType.Health;

        // Clinic/Tenant Details
        public string ClinicName { get; set; } = "";
        public string? ClinicDocument { get; set; }
        public string? ClinicPhone { get; set; }
        public string? ClinicEmail { get; set; }
        public string? ClinicZipCode { get; set; }
        public string? ClinicStreet { get; set; }
        public string? ClinicNumber { get; set; }
        public string? ClinicComplement { get; set; }
        public string? ClinicNeighborhood { get; set; }
        public string? ClinicCity { get; set; }
        public string? ClinicState { get; set; }
        public string? ClinicGoogleMapsUrl { get; set; }
        public string? ClinicGoogleReviewUrl { get; set; }
        public string ClinicTimeZoneId { get; set; } = "America/Sao_Paulo";

        // Terminology Helpers
        public string GetPatientLabel(bool plural = false) => BusinessType switch
        {
            BusinessType.Health => plural ? "Pacientes" : "Paciente",
            BusinessType.Beauty => plural ? "Clientes" : "Cliente",
            BusinessType.Art => plural ? "Clientes" : "Cliente",
            BusinessType.Services => plural ? "Clientes" : "Cliente",
            _ => plural ? "Pacientes" : "Paciente"
        };

        public string GetEvolutionLabel() => BusinessType switch
        {
            BusinessType.Health => "Evolução",
            BusinessType.Beauty => "Histórico",
            BusinessType.Art => "Sessão",
            BusinessType.Services => "Atendimento",
            _ => "Acompanhamento"
        };

        public string GetAppointmentLabel(bool plural = false) => BusinessType switch
        {
            BusinessType.Health => plural ? "Consultas" : "Consulta",
            BusinessType.Beauty => plural ? "Sessões" : "Sessão",
            BusinessType.Art => plural ? "Sessões" : "Sessão",
            BusinessType.Services => plural ? "Atendimentos" : "Atendimento",
            _ => plural ? "Agendamentos" : "Agendamento"
        };

        public string GetHealthInfoLabel() => BusinessType switch
        {
            BusinessType.Health => "Informações Clínicas",
            BusinessType.Beauty => "Ficha Técnica",
            BusinessType.Art => "Anamnese",
            BusinessType.Services => "Dados Adicionais",
            _ => "Dados Extras"
        };

        public string GetFullLogoUrl()
        {
            if (string.IsNullOrEmpty(LogoUrl)) return "";
            if (LogoUrl.StartsWith("http") || LogoUrl.StartsWith("data:")) return LogoUrl;
            
            var baseAddress = _http.BaseAddress?.ToString().TrimEnd('/') ?? "";

            // Remove /api suffix if present, as static files are usually served from root
            if (baseAddress.EndsWith("/api", StringComparison.OrdinalIgnoreCase))
            {
                baseAddress = baseAddress.Substring(0, baseAddress.Length - 4);
            }

            return $"{baseAddress}/{LogoUrl.TrimStart('/')}";
        }

        public ClientSettingsService(ILocalStorageService localStorage, HttpClient http)
        {
            _localStorage = localStorage;
            _http = http;
        }

        public async Task LoadAppearanceOnlyAsync()
        {
            ClientSettingsDto? cached = null;
            try
            {
                cached = await _localStorage.GetItemAsync<ClientSettingsDto>(SettingsKey);
                if (!string.IsNullOrWhiteSpace(cached?.ThemePresetKey))
                {
                    ThemePresetKey = cached.ThemePresetKey;
                }
            }
            catch (Exception) { }

            try
            {
                var appearance = await _http.GetFromJsonAsync<AppearanceSettingsDto>("api/settings/appearance");
                if (appearance != null)
                {
                    PrimaryColor = string.IsNullOrWhiteSpace(appearance.PrimaryColor) ? "#FF4D1C" : appearance.PrimaryColor;
                    SecondaryColor = string.IsNullOrWhiteSpace(appearance.SecondaryColor) ? "#10B981" : appearance.SecondaryColor;
                    AppTitle = string.IsNullOrWhiteSpace(appearance.AppTitle) ? "PetFlow" : appearance.AppTitle;
                    SidebarTitle = AppTitle; 
                    LogoUrl = appearance.LogoUrl ?? "";
                    BusinessType = appearance.BusinessType;
                    ResolveActivePalette();
                }
            }
            catch (Exception)
            {
                if (cached != null)
                {
                    PrimaryColor = cached.PrimaryColor ?? "#FF4D1C";
                    SecondaryColor = cached.SecondaryColor ?? "#10B981";
                    ThemePresetKey = cached.ThemePresetKey ?? "kinetic";
                    AppTitle = cached.AppTitle ?? "PetFlow";
                    SidebarTitle = cached.SidebarTitle ?? "PetFlow";
                    LogoUrl = cached.LogoUrl ?? "";
                    BusinessType = cached.BusinessType;
                    ResolveActivePalette();
                }
            }
        }

        public async Task LoadSettingsAsync()
        {
            // 1. Try to load Appearance (Public)
            await LoadAppearanceOnlyAsync();

            // 2. Try to load Profile (Private)
            try
            {
                var profile = await _http.GetFromJsonAsync<UserProfileDto>("api/settings/profile");
                if (profile != null)
                {
                    Nickname = profile.Nickname;
                    FullName = profile.FullName;
                    Email = profile.Email;
                }
            }
            catch (Exception) { /* Fail silently if not logged in */ }

            // 3. Try to load Clinic Details (Private)
            try
            {
                var clinic = await _http.GetFromJsonAsync<ClinicSettingsDto>("api/settings/clinic");
                if (clinic != null)
                {
                    ClinicName = clinic.Name;
                    ClinicDocument = clinic.Document;
                    ClinicPhone = clinic.Phone;
                    ClinicEmail = clinic.Email;
                    ClinicZipCode = clinic.ZipCode;
                    ClinicStreet = clinic.Street;
                    ClinicNumber = clinic.Number;
                    ClinicComplement = clinic.Complement;
                    ClinicNeighborhood = clinic.Neighborhood;
                    ClinicCity = clinic.City;
                    ClinicState = clinic.State;
                    ClinicGoogleMapsUrl = clinic.GoogleMapsUrl;
                    ClinicGoogleReviewUrl = clinic.GoogleReviewUrl;
                    ClinicTimeZoneId = string.IsNullOrWhiteSpace(clinic.TimeZoneId) ? "America/Sao_Paulo" : clinic.TimeZoneId;
                }
            }
            catch (Exception) { /* Fail silently if not logged in */ }

            NotifyStateChanged();
        }

        public async Task SaveSettingsAsync()
        {
            // Save to Local Storage (Immediate feedback/persistence)
            var settings = new ClientSettingsDto
            {
                PrimaryColor = PrimaryColor,
                SecondaryColor = SecondaryColor,
                ThemePresetKey = ThemePresetKey,
                AppTitle = AppTitle,
                SidebarTitle = SidebarTitle,
                LogoUrl = LogoUrl,
                BusinessType = BusinessType
            };
            await _localStorage.SetItemAsync(SettingsKey, settings);

            // Save to API
            try
            {
                await _http.PostAsJsonAsync("api/settings/appearance", new AppearanceSettingsDto
                {
                    PrimaryColor = PrimaryColor,
                    SecondaryColor = SecondaryColor,
                    AppTitle = AppTitle,
                    LogoUrl = LogoUrl,
                    BusinessType = BusinessType
                });

                await _http.PostAsJsonAsync("api/settings/profile", new UserProfileDto
                {
                    Nickname = Nickname,
                    FullName = FullName ?? ""
                });

                await _http.PostAsJsonAsync("api/settings/clinic", new ClinicSettingsDto
                {
                    Name = ClinicName,
                    Document = ClinicDocument,
                    Phone = ClinicPhone,
                    Email = ClinicEmail,
                    ZipCode = ClinicZipCode,
                    Street = ClinicStreet,
                    Number = ClinicNumber,
                    Complement = ClinicComplement,
                    Neighborhood = ClinicNeighborhood,
                    City = ClinicCity,
                    State = ClinicState,
                    GoogleMapsUrl = ClinicGoogleMapsUrl,
                    GoogleReviewUrl = ClinicGoogleReviewUrl,
                    TimeZoneId = ClinicTimeZoneId
                });
            }
            catch (Exception)
            {
                // Log or handle error
            }

            NotifyStateChanged();
        }

        public async Task<bool> ChangePasswordAsync(ChangePasswordDto dto)
        {
            var response = await _http.PostAsJsonAsync("api/settings/change-password", dto);
            return response.IsSuccessStatusCode;
        }

        public async Task<string?> UploadLogoAsync(Stream fileStream, string fileName)
        {
            var content = new MultipartFormDataContent();
            var streamContent = new StreamContent(fileStream);
            content.Add(streamContent, "file", fileName);

            var response = await _http.PostAsync("api/settings/upload-logo", content);
            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadFromJsonAsync<LogoUploadResult>();
                if (result != null)
                {
                    LogoUrl = result.Url;
                    return LogoUrl;
                }
            }
            return null;
        }

        private void NotifyStateChanged() => OnChange?.Invoke();
    }

    public class LogoUploadResult
    {
        public string Url { get; set; } = string.Empty;
    }

    public record StudioPalettePreset(
        string Key,
        string Label,
        string Subtitle,
        string Badge,
        string Bg,
        string Dot,
        string Surface,
        string Surface2,
        string Border,
        string Ink,
        string Muted,
        string Visor,
        string Visor2,
        string VisorInk,
        string Primary,
        string Secondary,
        bool IsDark);

    public class ClientSettingsDto
    {
        public string? PrimaryColor { get; set; }
        public string? SecondaryColor { get; set; }
        public string? ThemePresetKey { get; set; }
        public string? AppTitle { get; set; }
        public string? SidebarTitle { get; set; }
        public string? LogoUrl { get; set; }
        public BusinessType BusinessType { get; set; }
    }
}
