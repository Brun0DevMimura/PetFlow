using Microsoft.AspNetCore.Identity;

namespace PetFlow.Domain.Entities
{
    public class ApplicationUser : IdentityUser
    {
        public string FullName { get; set; } = string.Empty;
        public string? Nickname { get; set; }
        public Guid? TenantId { get; set; }
        public virtual Tenant? Tenant { get; set; }
        public DateTime? ForceLogoutBefore { get; set; }
        /// <summary>
        /// Módulos/telas permitidos separados por vírgula (TEAM-03). Null utiliza o padrão do cargo.
        /// </summary>
        public string? AllowedModules { get; set; }

        /// <summary>
        /// P1 / TH2-14: Quando ativo para Profissional, restringe a visualização no Painel/Agenda/SecretarIA aos próprios pacientes/atendimentos.
        /// </summary>
        public bool RestrictToOwnPatients { get; set; } = false;

        // FIN-08 & APT-07: Comissão e cor na Agenda Visão de Balcão
        public CommissionType CommissionType { get; set; } = CommissionType.Percentage;
        public decimal CommissionValue { get; set; } = 0;
        public string? AgendaColor { get; set; }
    }
}
