using System.Security.Claims;

namespace PetFlow.Shared.Constants
{
    public record StudioModuleDefinition(string Key, string Label, string Description);

    /// <summary>
    /// Catálogo central de módulos/telas para controle granular de permissões (TEAM-03).
    /// </summary>
    public static class StudioModules
    {
        public const string Dashboard = "dashboard";
        public const string Agenda = "agenda";
        public const string Patients = "patients";
        public const string Anamnesis = "anamnesis";
        public const string Evolutions = "evolutions";
        public const string Finance = "finance";
        public const string Messages = "messages";
        public const string Settings = "settings";

        public static readonly IReadOnlyList<StudioModuleDefinition> All = new List<StudioModuleDefinition>
        {
            new(Dashboard, "Dashboard", "Painel principal com indicadores e agenda do dia"),
            new(Agenda, "Agenda", "Visualização e gerenciamento de agendamentos"),
            new(Patients, "Pacientes / Alunos", "Cadastro, busca e perfil de pacientes"),
            new(Anamnesis, "Anamnese", "Formulários clínicos e fichas de avaliação"),
            new(Evolutions, "Evoluções Clínicas", "Prontuário e registros de evolução das sessões"),
            new(Finance, "Financeiro", "Recebimentos, planos, produtos e PDV"),
            new(Messages, "Mensagens", "Templates e disparos de WhatsApp"),
            new(Settings, "Configurações", "Preferências pessoais e da clínica")
        };

        public static readonly HashSet<string> ValidKeys = All
            .Select(m => m.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        public static List<string> GetDefaultModulesForRoles(IEnumerable<string> roles)
        {
            var roleSet = roles.ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (roleSet.Contains("SuperAdmin") || roleSet.Contains("Admin"))
            {
                return All.Select(m => m.Key).ToList();
            }

            if (roleSet.Contains("Secretary"))
            {
                return new List<string> { Dashboard, Agenda, Patients, Anamnesis, Finance, Messages, Settings };
            }

            // Professional (default)
            return new List<string> { Dashboard, Agenda, Patients, Anamnesis, Evolutions, Messages, Settings };
        }

        public static List<string> ParseAllowedModules(string? csv, IEnumerable<string> roles)
        {
            var roleSet = roles.ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (roleSet.Contains("SuperAdmin") || roleSet.Contains("Admin"))
            {
                return All.Select(m => m.Key).ToList();
            }

            if (string.IsNullOrWhiteSpace(csv))
            {
                return GetDefaultModulesForRoles(roleSet);
            }

            return csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(k => ValidKeys.Contains(k))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static bool HasAccess(ClaimsPrincipal? user, string moduleKey)
        {
            if (user?.Identity?.IsAuthenticated != true) return false;
            if (user.IsInRole("SuperAdmin") || user.IsInRole("Admin")) return true;

            var moduleClaims = user.FindAll("module").Select(c => c.Value).ToList();
            if (moduleClaims.Count > 0)
            {
                return moduleClaims.Contains(moduleKey, StringComparer.OrdinalIgnoreCase);
            }

            // Fallback para tokens antigos gerados antes de TEAM-03
            var roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value)
                .Concat(user.FindAll("role").Select(c => c.Value));
            return GetDefaultModulesForRoles(roles).Contains(moduleKey, StringComparer.OrdinalIgnoreCase);
        }
    }
}
