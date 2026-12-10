namespace PetFlow.Shared.Constants
{
    public static class SubscriptionPlans
    {
        public const string Free = "Free"; // Ferramenta de marketing
        public const string Trial = "Trial"; // Período inicial
        public const string Starter = "Starter";
        public const string Basic = "Basic";
        public const string Pro = "Pro";
        public const string Professional = "Professional";
        public const string Enterprise = "Enterprise";

        public static int GetDefaultMaxUsers(string? plan) => plan?.Trim() switch
        {
            Free => 2,
            Trial => 3,
            Starter or Basic => 3,
            Pro or Professional => 5,
            Enterprise => 50,
            _ => 3
        };

        public static decimal GetDefaultPrice(string? plan) => plan?.Trim() switch
        {
            Free => 0,
            Trial => 0,
            Starter or Basic => 97.00m,
            Pro or Professional => 197.00m,
            Enterprise => 347.00m,
            _ => 97.00m
        };

        public const int DefaultTrialDays = 30;
        public const int DefaultGracePeriodDays = 3;
    }
}
