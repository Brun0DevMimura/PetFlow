namespace PetFlow.Shared.Utils
{
    /// <summary>
    /// APT-06 / APT-08: Helpers de rota de trânsito (Google Maps / Waze), cálculo de deslocamento e mensagem WhatsApp para Atendimento Domiciliar (Home Care).
    /// </summary>
    public static class HomeCareHelper
    {
        public static string BuildGoogleMapsUrl(string address) =>
            $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(address ?? string.Empty)}";

        public static string BuildGoogleMapsDirectionsUrl(string? originAddress, string destinationAddress)
        {
            if (string.IsNullOrWhiteSpace(originAddress))
                return BuildGoogleMapsUrl(destinationAddress);

            return $"https://www.google.com/maps/dir/?api=1&origin={Uri.EscapeDataString(originAddress)}&destination={Uri.EscapeDataString(destinationAddress ?? string.Empty)}&travelmode=driving";
        }

        public static string BuildWazeUrl(string address) =>
            $"https://waze.com/ul?q={Uri.EscapeDataString(address ?? string.Empty)}&navigate=yes";

        /// <summary>
        /// Calcula o custo estimado de deslocamento (taxa fixa + km efetivo * valor por km).
        /// </summary>
        public static decimal CalculateTravelCost(decimal? distanceKm, decimal costPerKm, decimal fixedFee = 0, bool roundTrip = false)
        {
            if (distanceKm == null || distanceKm <= 0)
                return Math.Max(0, Math.Round(fixedFee, 2));

            var effectiveKm = roundTrip ? distanceKm.Value * 2m : distanceKm.Value;
            var total = fixedFee + (effectiveKm * Math.Max(0, costPerKm));
            return Math.Max(0, Math.Round(total, 2));
        }

        /// <summary>
        /// Calcula distância geodésica (Haversine) em km com fator viário urbano padrão (1.30x).
        /// </summary>
        public static decimal CalculateHaversineRoadKm(double lat1, double lon1, double lat2, double lon2, double roadFactor = 1.30)
        {
            const double earthRadiusKm = 6371.0;
            var dLat = DegreesToRadians(lat2 - lat1);
            var dLon = DegreesToRadians(lon2 - lon1);
            var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                    Math.Cos(DegreesToRadians(lat1)) * Math.Cos(DegreesToRadians(lat2)) *
                    Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
            var directKm = earthRadiusKm * c;
            return Math.Round((decimal)(directKm * roadFactor), 2);
        }

        private static double DegreesToRadians(double deg) => deg * (Math.PI / 180.0);

        public static string BuildRouteWhatsAppMessage(string patientName, string address, DateTime start, decimal? distanceKm = null, decimal? travelCost = null)
        {
            var extra = string.Empty;
            if (distanceKm.HasValue && distanceKm.Value > 0)
            {
                extra += $"📏 Distância estimada: {distanceKm.Value:N1} km\n";
            }
            if (travelCost.HasValue && travelCost.Value > 0)
            {
                extra += $"⛽ Custo deslocamento: R$ {travelCost.Value:N2}\n";
            }

            return $"🏠 *Atendimento Domiciliar (Home Care)*\n" +
                   $"Paciente: {patientName}\n" +
                   $"Horário: {start:dd/MM/yyyy HH:mm}\n" +
                   $"Endereço: {address}\n" +
                   extra + "\n" +
                   $"📍 Google Maps: {BuildGoogleMapsUrl(address)}\n" +
                   $"🚗 Waze: {BuildWazeUrl(address)}\n\n" +
                   $"📝 Lembrete: após finalizar a sessão, registre a evolução clínica no PetFlow.";
        }
    }
}
