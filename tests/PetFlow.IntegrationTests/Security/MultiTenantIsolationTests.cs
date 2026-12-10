using System.Net;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Domain.Enums;
using PetFlow.Infrastructure.Data;
using Xunit;

namespace PetFlow.IntegrationTests.Security
{
    /// <summary>
    /// TST-03: Testes de Isolamento Multi-Tenant (Data Leak Prevention) e Blindagem de Endpoints (SEC-01/SEC-05/SEC-07).
    /// </summary>
    public class MultiTenantIsolationTests : IClassFixture<CustomWebApplicationFactory<Program>>
    {
        private readonly CustomWebApplicationFactory<Program> _factory;

        public MultiTenantIsolationTests(CustomWebApplicationFactory<Program> factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task GlobalQueryFilters_ShouldPreventCrossTenantReads()
        {
            var dbName = $"MultiTenantRead_{Guid.NewGuid()}";
            var tenantA = Guid.NewGuid();
            var tenantB = Guid.NewGuid();

            var options = new DbContextOptionsBuilder<PetFlowDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options;

            // Seed data as Tenant A
            var userA = new Mock<ICurrentUserService>();
            userA.Setup(u => u.TenantId).Returns(tenantA);

            await using (var ctxA = new PetFlowDbContext(options, userA.Object))
            {
                var patientA = new Patient { Id = Guid.NewGuid(), TenantId = tenantA, FullName = "Paciente Secreto A", Phone = "11911111111" };
                ctxA.Patients.Add(patientA);
                ctxA.Plans.Add(new Plan { Id = Guid.NewGuid(), TenantId = tenantA, Name = "Plano A", Price = 300m, Type = PlanType.Monthly, Active = true });
                ctxA.Payments.Add(new Payment { Id = Guid.NewGuid(), TenantId = tenantA, PatientId = patientA.Id, Amount = 300m, DueDate = DateTime.Today, Status = PaymentStatus.Pending });
                await ctxA.SaveChangesAsync();
            }

            // Query as Tenant B -> must see ZERO records from Tenant A
            var userB = new Mock<ICurrentUserService>();
            userB.Setup(u => u.TenantId).Returns(tenantB);

            await using (var ctxB = new PetFlowDbContext(options, userB.Object))
            {
                (await ctxB.Patients.ToListAsync()).Should().BeEmpty();
                (await ctxB.Plans.ToListAsync()).Should().BeEmpty();
                (await ctxB.Payments.ToListAsync()).Should().BeEmpty();
            }
        }

        [Fact]
        public async Task SaveChangesAsync_ShouldBlockCrossTenantModificationAndIdorTampering()
        {
            var dbName = $"MultiTenantWrite_{Guid.NewGuid()}";
            var tenantA = Guid.NewGuid();
            var tenantB = Guid.NewGuid();
            var patientId = Guid.NewGuid();

            var options = new DbContextOptionsBuilder<PetFlowDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options;

            var userA = new Mock<ICurrentUserService>();
            userA.Setup(u => u.TenantId).Returns(tenantA);

            await using (var ctxA = new PetFlowDbContext(options, userA.Object))
            {
                ctxA.Patients.Add(new Patient { Id = patientId, TenantId = tenantA, FullName = "Paciente A", Phone = "11900000000" });
                await ctxA.SaveChangesAsync();
            }

            var userB = new Mock<ICurrentUserService>();
            userB.Setup(u => u.TenantId).Returns(tenantB);

            await using (var ctxB = new PetFlowDbContext(options, userB.Object))
            {
                var leaked = await ctxB.Patients.IgnoreQueryFilters().FirstAsync(p => p.Id == patientId);
                leaked.FullName = "Hacked By Tenant B";

                Func<Task> act = async () => await ctxB.SaveChangesAsync();
                await act.Should().ThrowAsync<UnauthorizedAccessException>();
            }
        }

        [Fact]
        public async Task SuperAdmin_CanPerformCrossTenantOperations_ForGovernanceAndHardDelete()
        {
            var dbName = Guid.NewGuid().ToString();
            var tenantA = Guid.NewGuid();
            var superAdminTenant = Guid.NewGuid();
            var patientId = Guid.NewGuid();

            var options = new DbContextOptionsBuilder<PetFlowDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options;

            var userA = new Mock<ICurrentUserService>();
            userA.Setup(u => u.TenantId).Returns(tenantA);

            await using (var ctxA = new PetFlowDbContext(options, userA.Object))
            {
                ctxA.Patients.Add(new Patient { Id = patientId, TenantId = tenantA, FullName = "Paciente do Tenant A", Phone = "11900000000" });
                await ctxA.SaveChangesAsync();
            }

            var superAdminUser = new Mock<ICurrentUserService>();
            superAdminUser.Setup(u => u.TenantId).Returns(superAdminTenant);
            superAdminUser.Setup(u => u.IsSuperAdmin).Returns(true);

            await using (var ctxSuperAdmin = new PetFlowDbContext(options, superAdminUser.Object))
            {
                var patient = await ctxSuperAdmin.Patients.IgnoreQueryFilters().FirstAsync(p => p.Id == patientId);
                patient.FullName = "Atualizado pelo SuperAdmin";
                ctxSuperAdmin.Patients.Remove(patient);

                Func<Task> act = async () => await ctxSuperAdmin.SaveChangesAsync();
                await act.Should().NotThrowAsync();
            }
        }

        [Theory]
        [InlineData("/api/saas/overview")]
        [InlineData("/api/system/telemetry")]
        [InlineData("/api/audit/paged")]
        public async Task SuperAdminEndpoints_ShouldRejectUnauthenticatedRequests(string url)
        {
            var client = _factory.CreateClient();
            var response = await client.GetAsync(url);

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task TestEmailEndpoint_ShouldRequireSuperAdminAuth_NotAnonymous()
        {
            var client = _factory.CreateClient();
            var response = await client.PostAsync("/api/settings/test-email?to=attacker@example.com", null);

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task ApiResponses_ShouldIncludeSecurityHeaders()
        {
            var client = _factory.CreateClient();
            var response = await client.GetAsync("/api/test/ping");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Headers.Should().ContainKey("X-Content-Type-Options");
            response.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
            response.Headers.Should().ContainKey("X-Frame-Options");
            response.Headers.GetValues("X-Frame-Options").Should().Contain("DENY");
        }

        [Fact]
        public async Task SettingsController_ProfileAndChangePassword_ShouldEnforceImpersonateRules()
        {
            var options = new DbContextOptionsBuilder<PetFlowDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            var studioTenantId = Guid.NewGuid();
            var studioUserId = Guid.NewGuid().ToString();
            var superAdminUserId = Guid.NewGuid().ToString();

            // Mock do CurrentUserService simulando sessão de suporte (Impersonate)
            var impersonateUserService = new Mock<ICurrentUserService>();
            impersonateUserService.Setup(u => u.TenantId).Returns(studioTenantId);
            impersonateUserService.Setup(u => u.UserId).Returns(superAdminUserId); // Ator real (LGPD / não-repúdio)
            impersonateUserService.Setup(u => u.IsImpersonating).Returns(true);
            impersonateUserService.Setup(u => u.ImpersonatedUserId).Returns(studioUserId);
            impersonateUserService.Setup(u => u.ImpersonatedUserName).Returns("Gestora do Studio Pilates");
            impersonateUserService.Setup(u => u.ImpersonatedUserEmail).Returns("gestora@pilates.com");

            var userStoreMock = new Mock<Microsoft.AspNetCore.Identity.IUserStore<ApplicationUser>>();
            var userManagerMock = new Mock<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>(
                userStoreMock.Object, null!, null!, null!, null!, null!, null!, null!, null!);

            var studioUser = new ApplicationUser
            {
                Id = studioUserId,
                TenantId = studioTenantId,
                FullName = "Gestora do Studio Pilates",
                Nickname = "Gestora",
                Email = "gestora@pilates.com",
                UserName = "gestora@pilates.com"
            };

            userManagerMock.Setup(m => m.FindByIdAsync(studioUserId))
                .ReturnsAsync(studioUser);

            var dbContext = new PetFlowDbContext(options, impersonateUserService.Object);
            var envMock = new Mock<Microsoft.AspNetCore.Hosting.IWebHostEnvironment>();
            var emailMock = new Mock<IEmailService>();

            var controller = new PetFlow.Api.Controllers.SettingsController(
                dbContext,
                impersonateUserService.Object,
                userManagerMock.Object,
                envMock.Object,
                emailMock.Object);

            // 1. GetProfile sob impersonate deve retornar o perfil do usuário delegado do estúdio, NÃO do SuperAdmin
            var profileResult = await controller.GetProfile();
            var okResult = profileResult.Result.Should().BeOfType<Microsoft.AspNetCore.Mvc.OkObjectResult>().Subject;
            var profileDto = okResult.Value.Should().BeOfType<PetFlow.Shared.DTOs.Settings.UserProfileDto>().Subject;
            profileDto.Email.Should().Be("gestora@pilates.com");
            profileDto.FullName.Should().Be("Gestora do Studio Pilates");

            // 2. ChangePassword sob impersonate deve retornar 403 Forbidden para impedir sequestro de credencial
            var changePasswordResult = await controller.ChangePassword(new PetFlow.Shared.DTOs.Settings.ChangePasswordDto
            {
                CurrentPassword = "OldPassword123!",
                NewPassword = "NewPassword123!",
                ConfirmPassword = "NewPassword123!"
            });

            var statusCodeResult = changePasswordResult.Should().BeOfType<Microsoft.AspNetCore.Mvc.ObjectResult>().Subject;
            statusCodeResult.StatusCode.Should().Be(403);
        }

        [Fact]
        public void CurrentUserService_ShouldRecognizeSuperAdmin_FromStandardAndShortRoleClaims()
        {
            // Cenário 1: Claim standard ClaimTypes.Role
            var context1 = new Microsoft.AspNetCore.Http.DefaultHttpContext();
            context1.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Role, "SuperAdmin")
            }, "TestAuth"));
            var accessorMock1 = new Mock<Microsoft.AspNetCore.Http.IHttpContextAccessor>();
            accessorMock1.Setup(a => a.HttpContext).Returns(context1);
            var service1 = new PetFlow.Infrastructure.Services.CurrentUserService(accessorMock1.Object);
            service1.IsSuperAdmin.Should().BeTrue();

            // Cenário 2: Claim short "role" (comum em JWT serializado / JsonWebTokenHandler)
            var context2 = new Microsoft.AspNetCore.Http.DefaultHttpContext();
            context2.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim("role", "SuperAdmin")
            }, "TestAuth"));
            var accessorMock2 = new Mock<Microsoft.AspNetCore.Http.IHttpContextAccessor>();
            accessorMock2.Setup(a => a.HttpContext).Returns(context2);
            var service2 = new PetFlow.Infrastructure.Services.CurrentUserService(accessorMock2.Object);
            service2.IsSuperAdmin.Should().BeTrue();

            // Cenário 3: Usuário comum (sem role SuperAdmin)
            var context3 = new Microsoft.AspNetCore.Http.DefaultHttpContext();
            context3.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim("role", "Admin")
            }, "TestAuth"));
            var accessorMock3 = new Mock<Microsoft.AspNetCore.Http.IHttpContextAccessor>();
            accessorMock3.Setup(a => a.HttpContext).Returns(context3);
            var service3 = new PetFlow.Infrastructure.Services.CurrentUserService(accessorMock3.Object);
            service3.IsSuperAdmin.Should().BeFalse();
        }
    }
}
