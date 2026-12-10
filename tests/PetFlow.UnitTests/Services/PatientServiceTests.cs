using FluentAssertions;
using Moq;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Infrastructure.Services;
using PetFlow.Shared.DTOs.Patients;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace PetFlow.UnitTests.Services
{
    public class PatientServiceTests
    {
        private readonly Mock<IPetFlowDbContext> _dbMock;
        private readonly Mock<IValidator<CreatePatientDto>> _createValidatorMock;
        private readonly Mock<IValidator<UpdatePatientDto>> _updateValidatorMock;
        private readonly Mock<IAuditLogService> _auditLogMock;
        private readonly PatientService _sut;

        public PatientServiceTests()
        {
            _dbMock = new Mock<IPetFlowDbContext>();
            _createValidatorMock = new Mock<IValidator<CreatePatientDto>>();
            _updateValidatorMock = new Mock<IValidator<UpdatePatientDto>>();
            _auditLogMock = new Mock<IAuditLogService>();

            // Setup default validation success
            _createValidatorMock.Setup(v => v.ValidateAsync(It.IsAny<CreatePatientDto>(), default))
                .ReturnsAsync(new ValidationResult());

            // Mock DbSet
            var mockSet = new Mock<DbSet<Patient>>();
            _dbMock.Setup(m => m.Patients).Returns(mockSet.Object);

            _sut = new PatientService(
                _dbMock.Object,
                _createValidatorMock.Object,
                _updateValidatorMock.Object,
                _auditLogMock.Object
            );
        }

        [Fact]
        public async Task CreatePatientAsync_ShouldNormalizeData()
        {
            // Arrange
            var dto = new CreatePatientDto
            {
                FullName = "  John Doe  ",
                Phone = "(11) 99999-9999",
                CPF = "123.456.789-00",
                Email = " John.Doe@Example.Com "
            };

            Patient? savedPatient = null;
            
            // For EF Core 7+, Add returns EntityEntry, but Moq might struggle with it if not careful.
            // However, PatientService just calls _context.Patients.Add(patient);
            _dbMock.Setup(m => m.Patients.Add(It.IsAny<Patient>()))
                .Callback<Patient>(p => savedPatient = p);

            // Act
            await _sut.CreatePatientAsync(dto);

            // Assert
            savedPatient.Should().NotBeNull();
            savedPatient!.FullName.Should().Be("John Doe");
            savedPatient.Phone.Should().Be("11999999999");
            savedPatient.CPF.Should().Be("12345678900");
            savedPatient.Email.Should().Be("john.doe@example.com");
        }

        [Fact]
        public async Task CreatePatientAsync_ShouldTruncateLongData()
        {
            // Arrange
            var dto = new CreatePatientDto
            {
                FullName = new string('A', 150), // Max is 100
                Phone = "123456789012345678901234567890", // Max is 20
            };

            Patient? savedPatient = null;
            _dbMock.Setup(m => m.Patients.Add(It.IsAny<Patient>()))
                .Callback<Patient>(p => savedPatient = p);

            // Act
            await _sut.CreatePatientAsync(dto);

            // Assert
            savedPatient.Should().NotBeNull();
            savedPatient!.FullName.Length.Should().Be(100);
            savedPatient.Phone.Length.Should().Be(20);
        }
    }
}
