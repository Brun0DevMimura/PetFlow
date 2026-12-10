using Blazored.LocalStorage;
using Microsoft.AspNetCore.Components.Authorization;
using PetFlow.Blazor.Auth;
using PetFlow.Shared.DTOs.Auth;
using PetFlow.Shared.DTOs.Common;
using PetFlow.Shared.DTOs.Audit;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace PetFlow.Blazor.Services
{
    public class AuthService : IAuthService
    {
        private readonly HttpClient _httpClient;
        private readonly ILocalStorageService _localStorage;
        private readonly AuthenticationStateProvider _authStateProvider;

        public AuthService(HttpClient httpClient, ILocalStorageService localStorage, AuthenticationStateProvider authStateProvider)
        {
            _httpClient = httpClient;
            _localStorage = localStorage;
            _authStateProvider = authStateProvider;
        }

        public async Task<LoginResponse> Login(LoginRequest request)
        {
            var result = await _httpClient.PostAsJsonAsync("api/auth/login", request);
            if (!result.IsSuccessStatusCode)
            {
                var error = await result.Content.ReadAsStringAsync();
                throw new Exception(error);
            }

            var response = await result.Content.ReadFromJsonAsync<LoginResponse>();
            await _localStorage.RemoveItemAsync("superadmin_original_token");
            await _localStorage.RemoveItemAsync("impersonate_tenant_name");
            await _localStorage.SetItemAsync("authToken", response!.Token);
            
            ((CustomAuthenticationStateProvider)_authStateProvider).MarkUserAsAuthenticated(response.Token);
            
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", response.Token);
            OnImpersonateStateChanged?.Invoke();

            return response;
        }

        public async Task Register(RegisterRequest request)
        {
            var result = await _httpClient.PostAsJsonAsync("api/auth/register", request);
            if (!result.IsSuccessStatusCode)
            {
                var error = await result.Content.ReadAsStringAsync();
                
                try 
                {
                    // Tenta formatar erro de validação do Identity (Array de erros)
                    var errors = System.Text.Json.JsonSerializer.Deserialize<List<IdentityErrorDetail>>(error);
                    if (errors != null && errors.Count > 0)
                    {
                        var messages = errors.Select(e => TranslateIdentityError(e));
                        var errorMessage = string.Join("\n", messages);
                        throw new Exception(errorMessage);
                    }
                }
                catch (System.Text.Json.JsonException)
                {
                    // Se não for JSON ou não for o formato esperado, ignora e lança o erro original
                }

                throw new Exception(error);
            }
        }

        public async Task ConfirmEmail(ConfirmEmailRequest request)
        {
            var result = await _httpClient.PostAsJsonAsync("api/auth/confirm-email", request);
            if (!result.IsSuccessStatusCode)
            {
                var error = await result.Content.ReadAsStringAsync();
                throw new Exception(error);
            }
        }

        public async Task ResendConfirmationEmail(ResendConfirmationEmailRequest request)
        {
            var result = await _httpClient.PostAsJsonAsync("api/auth/resend-confirmation-email", request);
            if (!result.IsSuccessStatusCode)
            {
                var error = await result.Content.ReadAsStringAsync();
                throw new Exception(error);
            }
        }

        public async Task ForgotPassword(ForgotPasswordRequest request)
        {
            var result = await _httpClient.PostAsJsonAsync("api/auth/forgot-password", request);
            if (!result.IsSuccessStatusCode)
            {
                var error = await result.Content.ReadAsStringAsync();
                throw new Exception(error);
            }
        }

        public async Task ResetPassword(ResetPasswordRequest request)
        {
            var result = await _httpClient.PostAsJsonAsync("api/auth/reset-password", request);
            if (!result.IsSuccessStatusCode)
            {
                var error = await result.Content.ReadAsStringAsync();
                throw new Exception(error);
            }
        }

        private string TranslateIdentityError(IdentityErrorDetail error)
        {
            return error.Code switch
            {
                "PasswordRequiresNonAlphanumeric" => "A senha deve conter pelo menos um caractere especial (@, #, etc).",
                "PasswordRequiresLower" => "A senha deve conter pelo menos uma letra minúscula.",
                "PasswordRequiresUpper" => "A senha deve conter pelo menos uma letra maiúscula.",
                "PasswordRequiresDigit" => "A senha deve conter pelo menos um número.",
                "PasswordTooShort" => "A senha deve ter pelo menos 6 caracteres.",
                "DuplicateUserName" => "Este e-mail já está cadastrado.",
                "DuplicateEmail" => "Este e-mail já está cadastrado.",
                "DefaultError" => "Ocorreu um erro desconhecido.",
                _ => error.Description
            };
        }

        private class IdentityErrorDetail
        {
            [System.Text.Json.Serialization.JsonPropertyName("code")]
            public string Code { get; set; } = string.Empty;
            
            [System.Text.Json.Serialization.JsonPropertyName("description")]
            public string Description { get; set; } = string.Empty;
        }

        public async Task Logout()
        {
            await _localStorage.RemoveItemAsync("authToken");
            await _localStorage.RemoveItemAsync("superadmin_original_token");
            await _localStorage.RemoveItemAsync("impersonate_tenant_name");
            ((CustomAuthenticationStateProvider)_authStateProvider).MarkUserAsLoggedOut();
            _httpClient.DefaultRequestHeaders.Authorization = null;
            OnImpersonateStateChanged?.Invoke();
        }

        public async Task Invite(InviteRequest request)
        {
            var result = await _httpClient.PostAsJsonAsync("api/auth/invite", request);
            if (!result.IsSuccessStatusCode)
            {
                var error = await result.Content.ReadAsStringAsync();
                
                // Try parse validation errors
                try 
                {
                    // Check if it is a validation problem details
                    var validationErrors = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string[]>>(error);
                    if (validationErrors != null && validationErrors.Count > 0)
                    {
                        var messages = validationErrors.SelectMany(kvp => kvp.Value);
                        throw new Exception(string.Join("\n", messages));
                    }
                }
                catch (System.Text.Json.JsonException)
                {
                    // Not a validation dictionary, try simple string or just throw original
                }

                // Try to clean quotes if it is a simple json string
                if (error.StartsWith("\"") && error.EndsWith("\""))
                {
                    error = error.Trim('"');
                }

                throw new Exception(error);
            }
        }

        public async Task<List<TeamMemberDto>> GetTeam()
        {
            return await _httpClient.GetFromJsonAsync<List<TeamMemberDto>>("api/auth/team") ?? new();
        }

        public async Task<string> ResendTeamMemberEmail(string id)
        {
            var response = await _httpClient.PostAsync($"api/auth/team/{id}/resend-email", null);
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                throw new Exception(string.IsNullOrWhiteSpace(error) ? "Erro ao reenviar e-mail." : error.Trim('"'));
            }
            var body = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
            return body != null && body.TryGetValue("message", out var msg) ? msg : "E-mail reenviado com sucesso!";
        }

        public async Task<SupportResetLinkDto> SendTeamMemberPasswordReset(string id)
        {
            var response = await _httpClient.PostAsync($"api/auth/team/{id}/send-reset-password", null);
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                throw new Exception(string.IsNullOrWhiteSpace(error) ? "Erro ao gerar link de alteração de senha." : error.Trim('"'));
            }
            return (await response.Content.ReadFromJsonAsync<SupportResetLinkDto>())!;
        }

        public async Task<string> UpdateTeamMemberPermissions(string id, UpdateTeamMemberPermissionsRequest request)
        {
            var response = await _httpClient.PutAsJsonAsync($"api/auth/team/{id}/permissions", request);
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                throw new Exception(string.IsNullOrWhiteSpace(error) ? "Erro ao atualizar permissões." : error.Trim('"'));
            }
            return "Permissões atualizadas com sucesso!";
        }

        public async Task<TeamQuotaDto?> GetTeamQuota()
        {
            try
            {
                return await _httpClient.GetFromJsonAsync<TeamQuotaDto>("api/auth/team/quota");
            }
            catch
            {
                return null;
            }
        }

        public async Task DeleteMember(string id)
        {
            var result = await _httpClient.DeleteAsync($"api/auth/team/{id}");
            if (!result.IsSuccessStatusCode)
            {
                var error = await result.Content.ReadAsStringAsync();
                throw new Exception(error);
            }
        }

        public async Task<List<TenantDto>> GetTenants()
        {
            return await _httpClient.GetFromJsonAsync<List<TenantDto>>("api/auth/tenants") ?? new();
        }

        public async Task UpdateTenantSaaS(Guid id, TenantDto dto)
        {
            var result = await _httpClient.PostAsJsonAsync($"api/auth/tenants/{id}/saas", dto);
            if (!result.IsSuccessStatusCode)
            {
                var error = await result.Content.ReadAsStringAsync();
                throw new Exception(error);
            }
        }

        public async Task QuarantineTenant(Guid id, string? reason)
        {
            var result = await _httpClient.PostAsJsonAsync($"api/auth/tenants/{id}/quarantine", new QuarantineTenantRequest { Reason = reason });
            if (!result.IsSuccessStatusCode)
            {
                var error = await result.Content.ReadAsStringAsync();
                throw new Exception(error);
            }
        }

        public async Task UnquarantineTenant(Guid id)
        {
            var result = await _httpClient.PostAsync($"api/auth/tenants/{id}/unquarantine", null);
            if (!result.IsSuccessStatusCode)
            {
                var error = await result.Content.ReadAsStringAsync();
                throw new Exception(error);
            }
        }

        public async Task HardDeleteTenant(Guid id, string password, string confirmationPhrase)
        {
            var result = await _httpClient.PostAsJsonAsync($"api/auth/tenants/{id}/hard-delete", new HardDeleteTenantRequest
            {
                Password = password,
                ConfirmationPhrase = confirmationPhrase
            });
            if (!result.IsSuccessStatusCode)
            {
                var rawError = await result.Content.ReadAsStringAsync();
                try
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(rawError);
                    if (doc.RootElement.TryGetProperty("message", out var msgProp) && !string.IsNullOrWhiteSpace(msgProp.GetString()))
                    {
                        throw new Exception(msgProp.GetString());
                    }
                    if (doc.RootElement.TryGetProperty("Message", out var msgProp2) && !string.IsNullOrWhiteSpace(msgProp2.GetString()))
                    {
                        throw new Exception(msgProp2.GetString());
                    }
                }
                catch (System.Text.Json.JsonException)
                {
                    // Mantém o rawError caso não seja JSON
                }
                throw new Exception(rawError);
            }
        }

        public async Task<PetFlow.Shared.DTOs.System.SystemHealthDto?> GetSystemHealthTelemetry()
        {
            try
            {
                return await _httpClient.GetFromJsonAsync<PetFlow.Shared.DTOs.System.SystemHealthDto>("api/system/telemetry");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Telemetry] Falha ao buscar api/system/telemetry: {ex.Message}");
                return null;
            }
        }

        public event Action? OnImpersonateStateChanged;

        public async Task<LoginResponse> ImpersonateTenant(Guid tenantId, string? tenantName = null)
        {
            // Salvar token original do SuperAdmin para retorno instantâneo com 1 toque
            // Se já tínhamos um original salvo (troca direta de estúdio), preservamos o original
            var currentToken = await _localStorage.GetItemAsync<string>("authToken");
            var existingOriginal = await _localStorage.GetItemAsync<string>("superadmin_original_token");
            if (!string.IsNullOrEmpty(currentToken) && string.IsNullOrEmpty(existingOriginal))
            {
                await _localStorage.SetItemAsync("superadmin_original_token", currentToken);
            }

            if (!string.IsNullOrEmpty(tenantName))
            {
                await _localStorage.SetItemAsync("impersonate_tenant_name", tenantName);
            }

            var result = await _httpClient.PostAsync($"api/auth/impersonate/{tenantId}", null);
            if (!result.IsSuccessStatusCode)
            {
                var error = await result.Content.ReadAsStringAsync();
                if (string.IsNullOrWhiteSpace(error))
                {
                    error = $"Erro {(int)result.StatusCode} ({result.ReasonPhrase})";
                }
                throw new Exception(error);
            }

            var response = await result.Content.ReadFromJsonAsync<LoginResponse>();
            if (response == null || string.IsNullOrEmpty(response.Token))
            {
                throw new Exception("Resposta de autenticação inválida do servidor.");
            }

            await _localStorage.SetItemAsync("authToken", response.Token);
            
            ((CustomAuthenticationStateProvider)_authStateProvider).MarkUserAsAuthenticated(response.Token);
            
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", response.Token);

            OnImpersonateStateChanged?.Invoke();
            return response;
        }

        public async Task<bool> IsImpersonatingAsync()
        {
            try
            {
                var currentToken = await _localStorage.GetItemAsync<string>("authToken");
                var originalToken = await _localStorage.GetItemAsync<string>("superadmin_original_token");
                if (string.IsNullOrEmpty(currentToken) || string.IsNullOrEmpty(originalToken) || currentToken == originalToken)
                {
                    if (!string.IsNullOrEmpty(originalToken))
                    {
                        await _localStorage.RemoveItemAsync("superadmin_original_token");
                        await _localStorage.RemoveItemAsync("impersonate_tenant_name");
                    }
                    return false;
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public async Task<string?> GetImpersonateTenantNameAsync()
        {
            try
            {
                return await _localStorage.GetItemAsync<string>("impersonate_tenant_name");
            }
            catch
            {
                return null;
            }
        }

        public async Task ExitImpersonateAsync()
        {
            var originalToken = await _localStorage.GetItemAsync<string>("superadmin_original_token");
            if (string.IsNullOrEmpty(originalToken)) return;

            await _localStorage.RemoveItemAsync("superadmin_original_token");
            await _localStorage.RemoveItemAsync("impersonate_tenant_name");
            await _localStorage.SetItemAsync("authToken", originalToken);

            ((CustomAuthenticationStateProvider)_authStateProvider).MarkUserAsAuthenticated(originalToken);
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", originalToken);

            OnImpersonateStateChanged?.Invoke();
        }

        public async Task<List<PetFlow.Domain.Entities.AuditLog>> GetAuditLogs(Guid? tenantId = null, DateTime? startDate = null, DateTime? endDate = null)
        {
             var url = tenantId.HasValue ? $"api/audit/tenant/{tenantId}" : "api/audit";
             
             var queryParams = new List<string>();
             if (startDate.HasValue) queryParams.Add($"startDate={startDate.Value:yyyy-MM-ddTHH:mm:ss}");
             if (endDate.HasValue) queryParams.Add($"endDate={endDate.Value:yyyy-MM-ddTHH:mm:ss}");
             
             if (queryParams.Any())
             {
                 url += "?" + string.Join("&", queryParams);
             }

             return await _httpClient.GetFromJsonAsync<List<PetFlow.Domain.Entities.AuditLog>>(url) ?? new();
        }

        public async Task<PagedResultDto<PetFlow.Domain.Entities.AuditLog>> GetAuditLogsPaged(AuditLogFilterDto filter)
        {
            var queryParams = new List<string>
            {
                $"pageNumber={filter.PageNumber}",
                $"pageSize={filter.PageSize}"
            };

            if (filter.TenantId.HasValue && filter.TenantId.Value != Guid.Empty)
                queryParams.Add($"tenantId={filter.TenantId.Value}");

            if (!string.IsNullOrWhiteSpace(filter.Action))
                queryParams.Add($"action={Uri.EscapeDataString(filter.Action)}");

            if (!string.IsNullOrWhiteSpace(filter.EntityName))
                queryParams.Add($"entityName={Uri.EscapeDataString(filter.EntityName)}");

            if (!string.IsNullOrWhiteSpace(filter.EntityId))
                queryParams.Add($"entityId={Uri.EscapeDataString(filter.EntityId)}");

            if (!string.IsNullOrWhiteSpace(filter.UserId))
                queryParams.Add($"userId={Uri.EscapeDataString(filter.UserId)}");

            if (!string.IsNullOrWhiteSpace(filter.Search))
                queryParams.Add($"search={Uri.EscapeDataString(filter.Search)}");

            if (filter.StartDate.HasValue)
                queryParams.Add($"startDate={filter.StartDate.Value:yyyy-MM-ddTHH:mm:ss}");

            if (filter.EndDate.HasValue)
                queryParams.Add($"endDate={filter.EndDate.Value:yyyy-MM-ddTHH:mm:ss}");

            var url = $"api/audit/paged?{string.Join("&", queryParams)}";
            return await _httpClient.GetFromJsonAsync<PagedResultDto<PetFlow.Domain.Entities.AuditLog>>(url) ?? new();
        }

        public async Task<PagedResultDto<SystemExceptionDto>> GetSystemExceptionsPaged(SystemExceptionFilterDto filter)
        {
            var queryParams = new List<string>
            {
                $"pageNumber={filter.PageNumber}",
                $"pageSize={filter.PageSize}"
            };

            if (filter.TenantId.HasValue && filter.TenantId.Value != Guid.Empty)
                queryParams.Add($"tenantId={filter.TenantId.Value}");

            if (filter.IsResolved.HasValue)
                queryParams.Add($"isResolved={filter.IsResolved.Value}");

            if (!string.IsNullOrWhiteSpace(filter.Search))
                queryParams.Add($"search={Uri.EscapeDataString(filter.Search)}");

            if (filter.StartDate.HasValue)
                queryParams.Add($"startDate={filter.StartDate.Value:yyyy-MM-ddTHH:mm:ss}");

            if (filter.EndDate.HasValue)
                queryParams.Add($"endDate={filter.EndDate.Value:yyyy-MM-ddTHH:mm:ss}");

            var url = $"api/audit/errors?{string.Join("&", queryParams)}";
            return await _httpClient.GetFromJsonAsync<PagedResultDto<SystemExceptionDto>>(url) ?? new();
        }

        public async Task<SystemExceptionSummaryDto?> GetSystemExceptionsSummary()
        {
            return await _httpClient.GetFromJsonAsync<SystemExceptionSummaryDto>("api/audit/errors/summary");
        }

        public async Task ResolveSystemException(Guid id, string? notes = null)
        {
            var result = await _httpClient.PostAsJsonAsync($"api/audit/errors/{id}/resolve", new { Notes = notes });
            if (!result.IsSuccessStatusCode)
            {
                throw new Exception(await result.Content.ReadAsStringAsync());
            }
        }

        public async Task<int> CleanupExceptionsAsync(int days = 30)
        {
            var result = await _httpClient.DeleteAsync($"api/audit/errors/cleanup?days={days}");
            if (result.IsSuccessStatusCode)
            {
                var content = await result.Content.ReadFromJsonAsync<CleanupResult>();
                return content?.Count ?? 0;
            }
            return 0;
        }

        public async Task<int> CleanupLogsAsync(int days = 7)
        {
            var result = await _httpClient.DeleteAsync($"api/audit/cleanup?days={days}");
            if (result.IsSuccessStatusCode)
            {
                var content = await result.Content.ReadFromJsonAsync<CleanupResult>();
                return content?.Count ?? 0;
            }
            return 0;
        }

        private class CleanupResult { public int Count { get; set; } }

        public async Task<List<PetFlow.Domain.Entities.SystemNotification>> GetAllNotifications()
        {
            return await _httpClient.GetFromJsonAsync<List<PetFlow.Domain.Entities.SystemNotification>>("api/notifications/all") ?? new();
        }

        public async Task CreateNotification(PetFlow.Domain.Entities.SystemNotification notification)
        {
            var result = await _httpClient.PostAsJsonAsync("api/notifications", notification);
            if (!result.IsSuccessStatusCode) throw new Exception(await result.Content.ReadAsStringAsync());
        }

        public async Task DeleteNotification(Guid id)
        {
            await _httpClient.DeleteAsync($"api/notifications/{id}");
        }

        public async Task ToggleNotification(Guid id)
        {
            await _httpClient.PostAsync($"api/notifications/{id}/toggle", null);
        }

        public async Task ForceLogoutAll()
        {
            await _httpClient.PostAsync("api/auth/force-logout-all", null);
        }

        public async Task ForceLogoutTenant(Guid tenantId)
        {
            await _httpClient.PostAsync($"api/auth/force-logout-tenant/{tenantId}", null);
        }

        public async Task<List<PetFlow.Domain.Entities.SystemNotification>> GetActiveNotifications()
        {
            return await _httpClient.GetFromJsonAsync<List<PetFlow.Domain.Entities.SystemNotification>>("api/notifications/active") ?? new();
        }

        public async Task LogUiEventAsync(string action, string entity, string? entityId, string? description)
        {
            await _httpClient.PostAsJsonAsync("api/audit/log", new { action, entityName = entity, entityId, description });
        }

        #region Kit de Suporte Rápido & WhatsApp (ADM-10 & ADM-15)
        public async Task<List<TenantSupportUserDto>> GetTenantSupportUsers(Guid tenantId)
        {
            return await _httpClient.GetFromJsonAsync<List<TenantSupportUserDto>>($"api/auth/tenants/{tenantId}/support-users") ?? new();
        }

        public async Task<SupportResetLinkDto> GenerateSupportResetLink(Guid tenantId, string? userId = null)
        {
            var url = string.IsNullOrWhiteSpace(userId) 
                ? $"api/auth/tenants/{tenantId}/generate-support-reset-link"
                : $"api/auth/tenants/{tenantId}/generate-support-reset-link?userId={Uri.EscapeDataString(userId)}";

            var response = await _httpClient.PostAsync(url, null);
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                throw new Exception(error);
            }

            return (await response.Content.ReadFromJsonAsync<SupportResetLinkDto>())!;
        }

        public async Task ConfirmUserEmailManual(Guid tenantId, string userId)
        {
            var response = await _httpClient.PostAsync($"api/auth/tenants/{tenantId}/users/{userId}/confirm-email-manual", null);
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                throw new Exception(error);
            }
        }

        public async Task UnlockUserAccount(Guid tenantId, string userId)
        {
            var response = await _httpClient.PostAsync($"api/auth/tenants/{tenantId}/users/{userId}/unlock-account", null);
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                throw new Exception(error);
            }
        }
        #endregion

        #region SaaS Billing & Métricas (ADM-04, ADM-06, ADM-12, SEC-06)
        public async Task<PetFlow.Shared.DTOs.SaaS.SaaSOverviewDto?> GetSaaSOverviewAsync()
        {
            try
            {
                return await _httpClient.GetFromJsonAsync<PetFlow.Shared.DTOs.SaaS.SaaSOverviewDto>("api/saas/overview");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[SaaS] Falha ao buscar api/saas/overview: {ex.Message}");
                return null;
            }
        }

        public async Task<List<PetFlow.Shared.DTOs.SaaS.StudioSaaSDetailDto>?> GetSaaSStudiosAsync()
        {
            try
            {
                return await _httpClient.GetFromJsonAsync<List<PetFlow.Shared.DTOs.SaaS.StudioSaaSDetailDto>>("api/saas/studios");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[SaaS] Falha ao buscar api/saas/studios: {ex.Message}");
                return null;
            }
        }

        public async Task<bool> UpdateStudioBillingAsync(Guid tenantId, PetFlow.Shared.DTOs.SaaS.UpdateStudioBillingRequest request)
        {
            var response = await _httpClient.PutAsJsonAsync($"api/saas/studios/{tenantId}/billing", request);
            return response.IsSuccessStatusCode;
        }

        public async Task<PetFlow.Shared.DTOs.SaaS.TenantBillingStatusDto?> GetTenantBillingStatusAsync()
        {
            try
            {
                return await _httpClient.GetFromJsonAsync<PetFlow.Shared.DTOs.SaaS.TenantBillingStatusDto>("api/saas/tenant-billing-status");
            }
            catch
            {
                return null;
            }
        }
        #endregion
    }
}
