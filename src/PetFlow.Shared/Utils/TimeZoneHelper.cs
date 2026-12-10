using System;
using System.Collections.Generic;

namespace PetFlow.Shared.Utils
{
    public class TimeZoneOption
    {
        public string Id { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string Offset { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    public static class TimeZoneHelper
    {
        public const string DefaultTimeZoneId = "America/Sao_Paulo";

        /// <summary>
        /// Lista estruturada dos principais fusos horários do Brasil e internacionais.
        /// </summary>
        public static readonly List<TimeZoneOption> AvailableTimeZones = new()
        {
            new TimeZoneOption
            {
                Id = "America/Sao_Paulo",
                DisplayName = "Horário de Brasília (SP, RJ, MG, Sul, Nordeste, GO, DF)",
                Offset = "UTC-3",
                Description = "Brasília, São Paulo, Rio de Janeiro, Curitiba, Salvador, Recife, Fortaleza"
            },
            new TimeZoneOption
            {
                Id = "America/Manaus",
                DisplayName = "Amazonas (Manaus, Roraima, Rondônia)",
                Offset = "UTC-4",
                Description = "Manaus, Boa Vista, Porto Velho"
            },
            new TimeZoneOption
            {
                Id = "America/Cuiaba",
                DisplayName = "Mato Grosso e Mato Grosso do Sul",
                Offset = "UTC-4",
                Description = "Cuiabá, Campo Grande"
            },
            new TimeZoneOption
            {
                Id = "America/Belem",
                DisplayName = "Pará e Amapá",
                Offset = "UTC-3",
                Description = "Belém, Macapá, Santarém"
            },
            new TimeZoneOption
            {
                Id = "America/Fortaleza",
                DisplayName = "Nordeste Oriental (Ceará, Maranhão, Piauí)",
                Offset = "UTC-3",
                Description = "Fortaleza, São Luís, Teresina"
            },
            new TimeZoneOption
            {
                Id = "America/Recife",
                DisplayName = "Nordeste Litoral (Pernambuco, Paraíba, Alagoas, Sergipe)",
                Offset = "UTC-3",
                Description = "Recife, João Pessoa, Maceió, Aracaju"
            },
            new TimeZoneOption
            {
                Id = "America/Bahia",
                DisplayName = "Bahia",
                Offset = "UTC-3",
                Description = "Salvador, Feira de Santana, Vitória da Conquista"
            },
            new TimeZoneOption
            {
                Id = "America/Rio_Branco",
                DisplayName = "Acre",
                Offset = "UTC-5",
                Description = "Rio Branco, Cruzeiro do Sul"
            },
            new TimeZoneOption
            {
                Id = "America/Noronha",
                DisplayName = "Fernando de Noronha",
                Offset = "UTC-2",
                Description = "Fernando de Noronha"
            },
            new TimeZoneOption
            {
                Id = "Europe/Lisbon",
                DisplayName = "Portugal (Lisboa, Porto - WET/WEST)",
                Offset = "UTC+0 / UTC+1",
                Description = "Lisboa, Porto, Funchal"
            },
            new TimeZoneOption
            {
                Id = "America/New_York",
                DisplayName = "Estados Unidos (Nova York, Miami - Eastern)",
                Offset = "UTC-5 / UTC-4",
                Description = "New York, Miami, Orlando"
            },
            new TimeZoneOption
            {
                Id = "UTC",
                DisplayName = "Tempo Universal Coordenado (UTC)",
                Offset = "UTC+0",
                Description = "UTC Padrão"
            }
        };

        /// <summary>
        /// Obtém o TimeZoneInfo de forma segura, com fallback entre IANA e IDs legados do Windows.
        /// </summary>
        public static TimeZoneInfo GetTimeZone(string? timeZoneId)
        {
            if (string.IsNullOrWhiteSpace(timeZoneId))
            {
                timeZoneId = DefaultTimeZoneId;
            }

            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            }
            catch (TimeZoneNotFoundException)
            {
                // Mapeamento de fallback para Windows
                var fallbackId = timeZoneId switch
                {
                    "America/Sao_Paulo" or "America/Fortaleza" or "America/Recife" or "America/Bahia" or "America/Belem" => "E. South America Standard Time",
                    "America/Manaus" => "SA Western Standard Time",
                    "America/Cuiaba" => "Central Brazilian Standard Time",
                    "America/Rio_Branco" => "SA Pacific Standard Time",
                    "America/Noronha" => "UTC-02",
                    "Europe/Lisbon" => "GMT Standard Time",
                    "America/New_York" => "Eastern Standard Time",
                    "UTC" => "UTC",
                    _ => "E. South America Standard Time"
                };

                try
                {
                    return TimeZoneInfo.FindSystemTimeZoneById(fallbackId);
                }
                catch
                {
                    return TimeZoneInfo.Utc;
                }
            }
            catch (InvalidTimeZoneException)
            {
                return TimeZoneInfo.Utc;
            }
        }

        /// <summary>
        /// Converte uma data UTC para o fuso horário especificado.
        /// </summary>
        public static DateTime ConvertUtcToTimeZone(DateTime utcDateTime, string? timeZoneId)
        {
            var tz = GetTimeZone(timeZoneId);
            var safeUtc = DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
            return TimeZoneInfo.ConvertTimeFromUtc(safeUtc, tz);
        }

        /// <summary>
        /// Converte uma data local do fuso especificado para UTC.
        /// </summary>
        public static DateTime ConvertTimeZoneToUtc(DateTime localDateTime, string? timeZoneId)
        {
            var tz = GetTimeZone(timeZoneId);
            var safeUnspecified = DateTime.SpecifyKind(localDateTime, DateTimeKind.Unspecified);
            return TimeZoneInfo.ConvertTimeToUtc(safeUnspecified, tz);
        }

        /// <summary>
        /// Retorna a data e hora atual calculada no fuso horário da clínica (ou Brasília por padrão).
        /// Evita descompasso em servidores Linux/Docker rodando em UTC (ex: 22h de sexta virar sábado).
        /// </summary>
        public static DateTime GetNow(string? timeZoneId = null)
        {
            var tz = GetTimeZone(timeZoneId);
            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        }

        /// <summary>
        /// Retorna a data atual pura (apenas Date/00:00:00) calculada no fuso horário da clínica.
        /// Substitui chamadas perigosas a DateTime.Today em servidores UTC.
        /// </summary>
        public static DateTime GetTodayDate(string? timeZoneId = null)
        {
            return GetNow(timeZoneId).Date;
        }
    }
}
