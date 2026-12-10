using FluentValidation;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Shared.DTOs.Patients;

namespace PetFlow.Application.Validators.Patients
{
    public class UpdatePatientValidator : AbstractValidator<UpdatePatientDto>
    {
        private readonly IPetFlowDbContext _context;

        public UpdatePatientValidator(IPetFlowDbContext context)
        {
            _context = context;

            RuleFor(x => x.FullName)
                .NotEmpty().WithMessage("O nome é obrigatório.")
                .MustAsync((dto, name, ct) => BeUniqueName(dto.Id, name, ct))
                .WithMessage("Já existe outro paciente cadastrado com este Nome.");

            // CAD-02: Telefone opcional; quando informado, mantém unicidade no estúdio
            RuleFor(x => x.Phone)
                .MustAsync((dto, phone, ct) => BeUniquePhone(dto.Id, phone, ct))
                .WithMessage("Já existe outro paciente cadastrado com este Telefone.")
                .When(x => !string.IsNullOrWhiteSpace(x.Phone));

            RuleFor(x => x.CPF)
                .MustAsync((dto, cpf, ct) => BeUniqueCPF(dto.Id, cpf, ct))
                .WithMessage("Já existe outro paciente cadastrado com este CPF.")
                .When(x => !string.IsNullOrEmpty(x.CPF));

            RuleFor(x => x.Email)
                .EmailAddress().WithMessage("E-mail inválido.")
                .MustAsync((dto, email, ct) => BeUniqueEmail(dto.Id, email, ct))
                .WithMessage("Já existe outro paciente cadastrado com este E-mail.")
                .When(x => !string.IsNullOrEmpty(x.Email));
        }

        private async Task<bool> BeUniqueName(Guid id, string name, CancellationToken ct)
        {
            return !await _context.Patients.AnyAsync(p => p.Id != id && p.FullName.ToLower() == name.ToLower(), ct);
        }

        private async Task<bool> BeUniquePhone(Guid id, string? phone, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(phone)) return true;
            return !await _context.Patients.AnyAsync(p => p.Id != id && p.Phone == phone, ct);
        }

        private async Task<bool> BeUniqueCPF(Guid id, string? cpf, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(cpf)) return true;
            return !await _context.Patients.AnyAsync(p => p.Id != id && p.CPF == cpf, ct);
        }

        private async Task<bool> BeUniqueEmail(Guid id, string? email, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(email)) return true;
            return !await _context.Patients.AnyAsync(p => p.Id != id && p.Email == email, ct);
        }
    }
}
