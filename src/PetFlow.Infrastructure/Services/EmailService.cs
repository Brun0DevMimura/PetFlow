using PetFlow.Application.Interfaces;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Net.Http;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace PetFlow.Infrastructure.Services
{
    public class EmailService : IEmailService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly IHostEnvironment _environment;
        private readonly ILogger<EmailService> _logger;

        public EmailService(
            IHttpClientFactory httpClientFactory, 
            IConfiguration configuration,
            IHostEnvironment environment,
            ILogger<EmailService> logger)
        {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _environment = environment;
            _logger = logger;
        }

        public async Task SendEmailAsync(string to, string subject, string body)
        {
            var isSent = false;
            string? lastError = null;

            // 1. Tenta envio via Brevo API HTTP (apenas se for chave de API xkeysib-, e não chave SMTP xsmtpsib-)
            var brevoApiKey = _configuration["Brevo:ApiKey"];
            var brevoFromEmail = _configuration["Brevo:FromEmail"] ?? _configuration["Smtp:FromEmail"];
            var brevoFromName = _configuration["Brevo:FromName"] ?? _configuration["Smtp:FromName"] ?? "PetFlow";

            if (!string.IsNullOrWhiteSpace(brevoApiKey) && !brevoApiKey.StartsWith("xsmtpsib", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(brevoFromEmail))
            {
                try
                {
                    isSent = await SendViaBrevoApiAsync(to, subject, body, brevoApiKey, brevoFromEmail, brevoFromName);
                }
                catch (Exception ex)
                {
                    lastError = $"[Brevo API] {ex.Message}";
                    _logger.LogWarning("Falha ao enviar e-mail via Brevo API para {To}: {Error}", to, ex.Message);
                }
            }

            // 2. Se não enviou via Brevo API, tenta via SMTP (Ex: smtp-relay.brevo.com:587)
            if (!isSent)
            {
                var smtpHost = _configuration["Smtp:Host"];
                var smtpPassword = _configuration["Smtp:Password"];
                if (!string.IsNullOrWhiteSpace(smtpHost) && !string.IsNullOrWhiteSpace(smtpPassword))
                {
                    try
                    {
                        isSent = await SendViaSmtpAsync(to, subject, body);
                    }
                    catch (Exception ex)
                    {
                        lastError = $"[SMTP] {ex.Message}";
                        _logger.LogWarning("Falha ao enviar e-mail via SMTP para {To}: {Error}", to, ex.Message);
                    }
                }
            }

            // 3. Se não enviou via Brevo/SMTP, tenta via Resend se configurado
            if (!isSent)
            {
                var resendApiKey = _configuration["Resend:ApiKey"];
                var resendFromEmail = _configuration["Resend:FromEmail"];
                var resendFromName = _configuration["Resend:FromName"] ?? "PetFlow";

                if (!string.IsNullOrWhiteSpace(resendApiKey) && !string.IsNullOrWhiteSpace(resendFromEmail))
                {
                    try
                    {
                        isSent = await SendViaResendAsync(to, subject, body, resendApiKey, resendFromEmail, resendFromName);
                    }
                    catch (Exception ex)
                    {
                        lastError = $"[Resend] {ex.Message}";
                        _logger.LogWarning("Falha ao enviar e-mail via Resend para {To}: {Error}", to, ex.Message);
                    }
                }
            }

            // 4. Se enviou com sucesso, encerra
            if (isSent)
            {
                _logger.LogInformation("E-mail para {To} enviado com sucesso. Assunto: {Subject}", to, subject);
                return;
            }

            // 5. Fallback de Log / Console (Essencial para Dev e Testes Locais sem travar a aplicação)
            PrintDevEmailFallback(to, subject, body, lastError);

            // Em produção, se a flag ThrowOnFailure for verdadeira, lança exceção para alertar monitoramento
            var throwOnFailure = _configuration.GetValue<bool>("Email:ThrowOnFailure", defaultValue: !_environment.IsDevelopment());
            if (throwOnFailure && !_environment.IsDevelopment())
            {
                throw new Exception($"Falha ao enviar e-mail para {to}. Último erro: {lastError ?? "Nenhum provedor de e-mail (Brevo/SMTP/Resend) configurado com sucesso."}");
            }
        }

        private async Task<bool> SendViaBrevoApiAsync(string to, string subject, string body, string apiKey, string fromEmail, string fromName)
        {
            var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Clear();
            client.DefaultRequestHeaders.Add("api-key", apiKey.Trim());
            client.DefaultRequestHeaders.Add("accept", "application/json");

            var payload = new
            {
                sender = new { name = fromName, email = fromEmail.Trim() },
                to = new[] { new { email = to.Trim() } },
                subject = subject,
                htmlContent = body
            };

            var jsonContent = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(payload),
                System.Text.Encoding.UTF8,
                "application/json");

            var response = await client.PostAsync("https://api.brevo.com/v3/smtp/email", jsonContent);
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                throw new Exception($"Status {response.StatusCode} - {errorContent}");
            }

            return true;
        }

        private async Task<bool> SendViaResendAsync(string to, string subject, string body, string apiKey, string fromEmail, string fromName)
        {
            var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);

            var emailData = new
            {
                from = !string.IsNullOrEmpty(fromName) ? $"{fromName} <{fromEmail}>" : fromEmail,
                to = new[] { to },
                subject = subject,
                html = body
            };

            var jsonContent = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(emailData),
                System.Text.Encoding.UTF8,
                "application/json");

            var response = await client.PostAsync("https://api.resend.com/emails", jsonContent);
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                throw new Exception($"Status {response.StatusCode} - {errorContent}");
            }

            return true;
        }

        private async Task<bool> SendViaSmtpAsync(string to, string subject, string body)
        {
            var host = _configuration["Smtp:Host"]!;
            var port = _configuration.GetValue<int>("Smtp:Port", 587);
            var userName = _configuration["Smtp:UserName"];
            var password = _configuration["Smtp:Password"];
            var enableSsl = _configuration.GetValue<bool>("Smtp:EnableSsl", true);
            var fromEmail = _configuration["Smtp:FromEmail"] ?? _configuration["Brevo:FromEmail"] ?? userName ?? "noreply@petflow.com";
            var fromName = _configuration["Smtp:FromName"] ?? _configuration["Brevo:FromName"] ?? "PetFlow";

            using var smtpClient = new SmtpClient(host, port)
            {
                EnableSsl = enableSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false,
                Timeout = 20000
            };

            if (!string.IsNullOrWhiteSpace(userName) && !string.IsNullOrWhiteSpace(password))
            {
                smtpClient.Credentials = new System.Net.NetworkCredential(userName.Trim(), password.Trim());
            }

            using var mailMessage = new MailMessage
            {
                From = new MailAddress(fromEmail.Trim(), fromName),
                Subject = subject,
                Body = body,
                IsBodyHtml = true
            };

            mailMessage.To.Add(to.Trim());

            await smtpClient.SendMailAsync(mailMessage);
            return true;
        }

        private void PrintDevEmailFallback(string to, string subject, string body, string? lastError)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\n========================================================================================");
            Console.WriteLine("[EMAIL FALLBACK / DEV MODE]");
            Console.WriteLine($"Para: {to}");
            Console.WriteLine($"Assunto: {subject}");
            if (!string.IsNullOrEmpty(lastError))
            {
                Console.WriteLine($"Motivo do Fallback: {lastError}");
            }

            // Extrai links (ex: links de confirmação, reset de senha, convite)
            var links = Regex.Matches(body, @"href=['""](https?://[^'""]+)['""]", RegexOptions.IgnoreCase);
            if (links.Count > 0)
            {
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine("Links detectados no corpo do e-mail:");
                foreach (Match match in links)
                {
                    Console.WriteLine($"  ➔ {match.Groups[1].Value}");
                }
            }

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("========================================================================================\n");
            Console.ResetColor();
        }
    }
}
