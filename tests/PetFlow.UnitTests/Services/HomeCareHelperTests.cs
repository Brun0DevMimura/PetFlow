using FluentAssertions;
using PetFlow.Shared.Utils;
using Xunit;

namespace PetFlow.UnitTests.Services
{
    public class HomeCareHelperTests
    {
        [Fact]
        public void BuildRouteUrlsAndMessage_ShouldIncludeMapsWazeAndEvolutionReminder()
        {
            var address = "Av. Paulista, 1000 - São Paulo";
            var maps = HomeCareHelper.BuildGoogleMapsUrl(address);
            var waze = HomeCareHelper.BuildWazeUrl(address);
            var msg = HomeCareHelper.BuildRouteWhatsAppMessage("Maria", address, new DateTime(2026, 12, 10, 15, 0, 0));

            maps.Should().Contain("google.com/maps/search");
            waze.Should().Contain("waze.com/ul");
            msg.Should().Contain("Maria");
            msg.Should().Contain("evolução clínica");
        }
    }
}
