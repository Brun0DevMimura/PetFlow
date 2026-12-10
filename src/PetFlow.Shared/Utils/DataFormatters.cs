using System.Text.RegularExpressions;

namespace PetFlow.Shared.Utils
{
    public static class DataFormatters
    {
        public static string FormatPhone(string? phone)
        {
            if (string.IsNullOrEmpty(phone)) return "";
            var digits = OnlyDigits(phone);
            
            if (digits.Length == 11)
                return Regex.Replace(digits, @"(\d{2})(\d{5})(\d{4})", "($1) $2-$3");
            if (digits.Length == 10)
                return Regex.Replace(digits, @"(\d{2})(\d{4})(\d{4})", "($1) $2-$3");
            
            return phone;
        }

        public static string FormatCPF(string? cpf)
        {
            if (string.IsNullOrEmpty(cpf)) return "";
            var digits = OnlyDigits(cpf);
            if (digits.Length == 11)
                return Regex.Replace(digits, @"(\d{3})(\d{3})(\d{3})(\d{2})", "$1.$2.$3-$4");
            return cpf;
        }

        public static string FormatRG(string? rg)
        {
            if (string.IsNullOrEmpty(rg)) return "";
            var digits = OnlyDigits(rg);
            if (digits.Length == 9)
                return Regex.Replace(digits, @"(\d{2})(\d{3})(\d{3})(\d{1})", "$1.$2.$3-$4");
            return rg;
        }

        public static string FormatCEP(string? cep)
        {
            if (string.IsNullOrEmpty(cep)) return "";
            var digits = OnlyDigits(cep);
            if (digits.Length == 8)
                return Regex.Replace(digits, @"(\d{5})(\d{3})", "$1-$2");
            return cep;
        }

        private static string OnlyDigits(string value)
        {
            return new string(value.Where(char.IsDigit).ToArray());
        }
    }
}
