using System;
using FluentAssertions;
using PetFlow.Shared.Utils;
using Xunit;

namespace PetFlow.UnitTests.Services
{
    public class TimeZoneSafetyTests
    {
        [Fact]
        public void GetTodayDate_Should_Reflect_SaoPaulo_Date_Even_When_Utc_Is_Next_Day()
        {
            // Cenário: 22h00 de Sexta-feira em Brasília (UTC-3).
            // Em UTC, já são 01h00 de Sábado do dia seguinte!
            // Exemplo: 2026-12-04 (Sexta) 22:00 BRT = 2026-12-05 (Sábado) 01:00 UTC.
            
            var fridayNightBrt = new DateTime(2026, 12, 4, 22, 0, 0, DateTimeKind.Unspecified);
            var saturdayEarlyUtc = new DateTime(2026, 12, 5, 1, 0, 0, DateTimeKind.Utc);

            // Conversão de UTC para SP
            var brtConverted = TimeZoneHelper.ConvertUtcToTimeZone(saturdayEarlyUtc, "America/Sao_Paulo");

            brtConverted.Day.Should().Be(4, "às 22h no Brasil ainda deve ser dia 4 (sexta), e não dia 5 (sábado)");
            brtConverted.DayOfWeek.Should().Be(DayOfWeek.Friday);
            brtConverted.Hour.Should().Be(22);
        }

        [Fact]
        public void TimeZoneHelper_Should_Fallback_Safely_For_Windows_And_Iana()
        {
            var tzIana = TimeZoneHelper.GetTimeZone("America/Sao_Paulo");
            tzIana.Should().NotBeNull();

            var tzWindows = TimeZoneHelper.GetTimeZone("E. South America Standard Time");
            tzWindows.Should().NotBeNull();

            var tzEmpty = TimeZoneHelper.GetTimeZone(null);
            tzEmpty.Should().NotBeNull();
        }

        [Fact]
        public void ConvertTimeZoneToUtc_And_Back_Should_Be_Lossless()
        {
            var localTime = new DateTime(2026, 11, 30, 14, 30, 0);
            var utcTime = TimeZoneHelper.ConvertTimeZoneToUtc(localTime, "America/Sao_Paulo");
            var backToLocal = TimeZoneHelper.ConvertUtcToTimeZone(utcTime, "America/Sao_Paulo");

            backToLocal.Should().Be(localTime);
        }
    }
}
