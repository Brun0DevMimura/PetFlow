using FluentValidation;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Shared.DTOs.Patients;

namespace PetFlow.Application.Validators.Patients
{
    public class CreatePatientValidator : AbstractValidator<CreatePatientDto>
    {
        private readonly IPetFlowDbContext _context;

        public CreatePatientValidator(IPetFlowDbContext context)
        {
            _context = context;

            RuleFor(x => x.FullName)
                .NotEmpty().WithMessage("O nome é obrigatório.")
                .MustAsync(BeUniqueName).WithMessage("Já existe um paciente cadastrado com este Nome.");

            // CAD-02: Telefone opcional; quando informado, mantém unicidade no estúdio
            RuleFor(x => x.Phone)
                .MustAsync(BeUniquePhone).WithMessage("Já existe um paciente cadastrado com este Telefone.")
                .When(x => !string.IsNullOrWhiteSpace(x.Phone));

            RuleFor(x => x.CPF)
                .MustAsync(BeUniqueCPF).WithMessage("Já existe um paciente cadastrado com este CPF.")
                .When(x => !string.IsNullOrEmpty(x.CPF));

            RuleFor(x => x.Email)
                .EmailAddress().WithMessage("E-mail inválido.")
                .MustAsync(BeUniqueEmail).WithMessage("Já existe um paciente cadastrado com este E-mail.")
                .When(x => !string.IsNullOrEmpty(x.Email));
        }

        private async Task<bool> BeUniqueName(string name, CancellationToken ct)
        {
            return !await _context.Patients.AnyAsync(p => p.FullName.ToLower() == name.ToLower(), ct);
        }

        private async Task<bool> BeUniquePhone(string? phone, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(phone)) return true;
            return !await _context.Patients.AnyAsync(p => p.Phone == phone, ct);
        }

        private async Task<bool> BeUniqueCPF(string? cpf, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(cpf)) return true;
            return !await _context.Patients.AnyAsync(p => p.CPF == cpf, ct);
        }

        private async Task<bool> BeUniqueEmail(string? email, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(email)) return true;
            return !await _context.Patients.AnyAsync(p => p.Email == email, ct);
        }
    }
}
