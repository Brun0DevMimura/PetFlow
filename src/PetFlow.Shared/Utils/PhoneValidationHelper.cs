using System.Text.RegularExpressions;

namespace PetFlow.Shared.Utils
{
    /// <summary>
    /// Validação e normalização de telefones para WhatsApp (INT-05).
    /// </summary>
    public static class PhoneValidationHelper
    {
        public static string NormalizeDigits(string? phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return string.Empty;
            return Regex.Replace(phone, @"\D", string.Empty);
        }

        public static bool IsValidWhatsAppPhone(string? phone)
        {
            var digits = NormalizeDigits(phone);
            if (digits.Length < 10 || digits.Length > 15) return false;

            // Rejeita sequências repetidas como 00000000000 ou 99999999999
            if (digits.Distinct().Count() <= 1) return false;

            return true;
        }

        public static string? FormatForWhatsApp(string? phone)
        {
            if (!IsValidWhatsAppPhone(phone)) return null;
            var digits = NormalizeDigits(phone);
            if (digits.Length == 10 || digits.Length == 11)
            {
                return "55" + digits;
            }
            return digits;
        }
    }
}
