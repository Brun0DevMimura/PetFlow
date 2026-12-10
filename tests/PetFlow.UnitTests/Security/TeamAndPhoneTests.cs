using System.Security.Claims;
using FluentAssertions;
using PetFlow.Shared.Constants;
using PetFlow.Shared.Utils;
using Xunit;

namespace PetFlow.UnitTests.Security
{
    public class TeamAndPhoneTests
    {
        [Theory]
        [InlineData("(11) 99999-8888", true, "5511999998888")]
        [InlineData("5511987654321", true, "5511987654321")]
        [InlineData("1133334444", true, "551133334444")]
        [InlineData("", false, null)]
        [InlineData(null, false, null)]
        [InlineData("12345", false, null)]
        [InlineData("00000000000", false, null)]
        [InlineData("99999999999", false, null)]
        public void PhoneValidationHelper_ShouldValidateAndFormatWhatsAppNumbers(string? input, bool expectedValid, string? expectedFormatted)
        {
            PhoneValidationHelper.IsValidWhatsAppPhone(input).Should().Be(expectedValid);
            PhoneValidationHelper.FormatForWhatsApp(input).Should().Be(expectedFormatted);
        }

        [Fact]
        public void StudioModules_ShouldEnforceCustomPermissionsForSecretaryAndProfessional()
        {
            var customIdentity = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Role, "Secretary"),
                new Claim("module", StudioModules.Dashboard),
                new Claim("module", StudioModules.Agenda),
                new Claim("module", StudioModules.Patients)
            }, "jwt");
            var secretary = new ClaimsPrincipal(customIdentity);

            StudioModules.HasAccess(secretary, StudioModules.Agenda).Should().BeTrue();
            StudioModules.HasAccess(secretary, StudioModules.Finance).Should().BeFalse();
            StudioModules.HasAccess(secretary, StudioModules.Evolutions).Should().BeFalse();
        }

        [Fact]
        public void StudioModules_AdminShouldAlwaysHaveFullAccess()
        {
            var adminIdentity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "Admin") }, "jwt");
            var admin = new ClaimsPrincipal(adminIdentity);

            foreach (var mod in StudioModules.All)
            {
                StudioModules.HasAccess(admin, mod.Key).Should().BeTrue();
            }
        }
    }
}
