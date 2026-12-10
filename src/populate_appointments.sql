-- =============================================
-- Script para Popular Agenda com Dados de Exemplo
-- StudioFlow - Agendamentos de Teste
-- =============================================

USE StudioFlowDb;
GO

PRINT '========================================';
PRINT 'Iniciando população de dados de teste';
PRINT '========================================';
PRINT '';

-- =============================================
-- 1. Verificar e criar pacientes de teste
-- =============================================

PRINT '1. Verificando pacientes...';

DECLARE @Patient1Id UNIQUEIDENTIFIER = NEWID();
DECLARE @Patient2Id UNIQUEIDENTIFIER = NEWID();
DECLARE @Patient3Id UNIQUEIDENTIFIER = NEWID();
DECLARE @Patient4Id UNIQUEIDENTIFIER = NEWID();
DECLARE @Patient5Id UNIQUEIDENTIFIER = NEWID();

-- Verificar se já existem pacientes
IF NOT EXISTS (SELECT 1 FROM Patients)
BEGIN
    PRINT '   Criando pacientes de teste...';
    
    INSERT INTO Patients (Id, FullName, Email, Phone, BirthDate, Address, CreatedAt)
    VALUES 
        (@Patient1Id, 'Maria Silva', 'maria.silva@email.com', '(11) 98765-4321', '1985-03-15', 'Rua das Flores, 123', GETDATE()),
        (@Patient2Id, 'João Santos', 'joao.santos@email.com', '(11) 98765-4322', '1990-07-22', 'Av. Paulista, 456', GETDATE()),
        (@Patient3Id, 'Ana Costa', 'ana.costa@email.com', '(11) 98765-4323', '1988-11-30', 'Rua Augusta, 789', GETDATE()),
        (@Patient4Id, 'Pedro Oliveira', 'pedro.oliveira@email.com', '(11) 98765-4324', '1992-05-18', 'Rua Consolação, 321', GETDATE()),
        (@Patient5Id, 'Carla Mendes', 'carla.mendes@email.com', '(11) 98765-4325', '1987-09-25', 'Av. Rebouças, 654', GETDATE());
    
    PRINT '   ✓ 5 pacientes criados com sucesso!';
END
ELSE
BEGIN
    PRINT '   ✓ Pacientes já existem no banco';
    
    -- Usar pacientes existentes
    SELECT TOP 1 @Patient1Id = Id FROM Patients ORDER BY CreatedAt;
    SELECT @Patient2Id = Id FROM Patients WHERE Id != @Patient1Id ORDER BY CreatedAt OFFSET 0 ROWS FETCH NEXT 1 ROWS ONLY;
    SELECT @Patient3Id = Id FROM Patients WHERE Id NOT IN (@Patient1Id, @Patient2Id) ORDER BY CreatedAt OFFSET 0 ROWS FETCH NEXT 1 ROWS ONLY;
    SELECT @Patient4Id = Id FROM Patients WHERE Id NOT IN (@Patient1Id, @Patient2Id, @Patient3Id) ORDER BY CreatedAt OFFSET 0 ROWS FETCH NEXT 1 ROWS ONLY;
    SELECT @Patient5Id = Id FROM Patients WHERE Id NOT IN (@Patient1Id, @Patient2Id, @Patient3Id, @Patient4Id) ORDER BY CreatedAt OFFSET 0 ROWS FETCH NEXT 1 ROWS ONLY;
    
    PRINT '   ✓ Usando pacientes existentes';
END

PRINT '';

-- =============================================
-- 2. Limpar agendamentos antigos (opcional)
-- =============================================

PRINT '2. Limpando agendamentos antigos...';

DELETE FROM Appointments;

PRINT '   ✓ Agendamentos antigos removidos';
PRINT '';

-- =============================================
-- 3. Criar agendamentos de teste
-- =============================================

PRINT '3. Criando agendamentos de teste...';

-- Data base: hoje
DECLARE @Today DATE = CAST(GETDATE() AS DATE);

-- Agendamentos para HOJE
PRINT '   Criando agendamentos para HOJE...';

INSERT INTO Appointments (Id, PatientId, Start, [End], Status, Notes, CreatedAt)
VALUES 
    -- Manhã
    (NEWID(), @Patient1Id, DATEADD(HOUR, 8, @Today), DATEADD(HOUR, 9, @Today), 1, 'Fisioterapia - Sessão inicial', GETDATE()),
    (NEWID(), @Patient2Id, DATEADD(MINUTE, 30, DATEADD(HOUR, 9, @Today)), DATEADD(MINUTE, 30, DATEADD(HOUR, 10, @Today)), 1, 'Pilates - Aula em grupo', GETDATE()),
    (NEWID(), @Patient3Id, DATEADD(HOUR, 11, @Today), DATEADD(HOUR, 12, @Today), 0, 'Avaliação postural', GETDATE()),
    
    -- Tarde
    (NEWID(), @Patient4Id, DATEADD(HOUR, 14, @Today), DATEADD(HOUR, 15, @Today), 1, 'RPG - Reeducação postural', GETDATE()),
    (NEWID(), @Patient5Id, DATEADD(MINUTE, 30, DATEADD(HOUR, 15, @Today)), DATEADD(MINUTE, 30, DATEADD(HOUR, 16, @Today)), 0, 'Pilates - Individual', GETDATE()),
    (NEWID(), @Patient1Id, DATEADD(HOUR, 17, @Today), DATEADD(HOUR, 18, @Today), 1, 'Fisioterapia - Continuação', GETDATE());

PRINT '   ✓ 6 agendamentos criados para HOJE';

-- Agendamentos para AMANHÃ
PRINT '   Criando agendamentos para AMANHÃ...';

DECLARE @Tomorrow DATE = DATEADD(DAY, 1, @Today);

INSERT INTO Appointments (Id, PatientId, Start, [End], Status, Notes, CreatedAt)
VALUES 
    (NEWID(), @Patient2Id, DATEADD(HOUR, 8, @Tomorrow), DATEADD(HOUR, 9, @Tomorrow), 0, 'Pilates - Matinal', GETDATE()),
    (NEWID(), @Patient3Id, DATEADD(HOUR, 10, @Tomorrow), DATEADD(HOUR, 11, @Tomorrow), 0, 'Fisioterapia', GETDATE()),
    (NEWID(), @Patient4Id, DATEADD(HOUR, 14, @Tomorrow), DATEADD(HOUR, 15, @Tomorrow), 0, 'RPG', GETDATE()),
    (NEWID(), @Patient5Id, DATEADD(HOUR, 16, @Tomorrow), DATEADD(HOUR, 17, @Tomorrow), 0, 'Pilates - Tarde', GETDATE());

PRINT '   ✓ 4 agendamentos criados para AMANHÃ';

-- Agendamentos para ESTA SEMANA
PRINT '   Criando agendamentos para ESTA SEMANA...';

DECLARE @Day2 DATE = DATEADD(DAY, 2, @Today);
DECLARE @Day3 DATE = DATEADD(DAY, 3, @Today);
DECLARE @Day4 DATE = DATEADD(DAY, 4, @Today);

INSERT INTO Appointments (Id, PatientId, Start, [End], Status, Notes, CreatedAt)
VALUES 
    -- Dia +2
    (NEWID(), @Patient1Id, DATEADD(HOUR, 9, @Day2), DATEADD(HOUR, 10, @Day2), 0, 'Fisioterapia', GETDATE()),
    (NEWID(), @Patient2Id, DATEADD(HOUR, 11, @Day2), DATEADD(HOUR, 12, @Day2), 0, 'Pilates', GETDATE()),
    (NEWID(), @Patient3Id, DATEADD(HOUR, 15, @Day2), DATEADD(HOUR, 16, @Day2), 0, 'Avaliação', GETDATE()),
    
    -- Dia +3
    (NEWID(), @Patient4Id, DATEADD(HOUR, 8, @Day3), DATEADD(HOUR, 9, @Day3), 0, 'RPG', GETDATE()),
    (NEWID(), @Patient5Id, DATEADD(HOUR, 10, @Day3), DATEADD(HOUR, 11, @Day3), 0, 'Pilates', GETDATE()),
    (NEWID(), @Patient1Id, DATEADD(HOUR, 14, @Day3), DATEADD(HOUR, 15, @Day3), 0, 'Fisioterapia', GETDATE()),
    
    -- Dia +4
    (NEWID(), @Patient2Id, DATEADD(HOUR, 9, @Day4), DATEADD(HOUR, 10, @Day4), 0, 'Pilates', GETDATE()),
    (NEWID(), @Patient3Id, DATEADD(HOUR, 16, @Day4), DATEADD(HOUR, 17, @Day4), 0, 'Fisioterapia', GETDATE());

PRINT '   ✓ 8 agendamentos criados para ESTA SEMANA';

-- Agendamentos para PRÓXIMA SEMANA
PRINT '   Criando agendamentos para PRÓXIMA SEMANA...';

DECLARE @NextWeek DATE = DATEADD(DAY, 7, @Today);

INSERT INTO Appointments (Id, PatientId, Start, [End], Status, Notes, CreatedAt)
VALUES 
    (NEWID(), @Patient1Id, DATEADD(HOUR, 8, @NextWeek), DATEADD(HOUR, 9, @NextWeek), 0, 'Fisioterapia', GETDATE()),
    (NEWID(), @Patient2Id, DATEADD(HOUR, 10, @NextWeek), DATEADD(HOUR, 11, @NextWeek), 0, 'Pilates', GETDATE()),
    (NEWID(), @Patient3Id, DATEADD(HOUR, 14, @NextWeek), DATEADD(HOUR, 15, @NextWeek), 0, 'RPG', GETDATE()),
    (NEWID(), @Patient4Id, DATEADD(HOUR, 16, @NextWeek), DATEADD(HOUR, 17, @NextWeek), 0, 'Pilates', GETDATE());

PRINT '   ✓ 4 agendamentos criados para PRÓXIMA SEMANA';

-- Agendamentos PASSADOS (para histórico)
PRINT '   Criando agendamentos PASSADOS (histórico)...';

DECLARE @Yesterday DATE = DATEADD(DAY, -1, @Today);
DECLARE @LastWeek DATE = DATEADD(DAY, -7, @Today);

INSERT INTO Appointments (Id, PatientId, Start, [End], Status, Notes, CreatedAt)
VALUES 
    -- Ontem (concluídos)
    (NEWID(), @Patient1Id, DATEADD(HOUR, 9, @Yesterday), DATEADD(HOUR, 10, @Yesterday), 3, 'Fisioterapia - Concluído', GETDATE()),
    (NEWID(), @Patient2Id, DATEADD(HOUR, 14, @Yesterday), DATEADD(HOUR, 15, @Yesterday), 3, 'Pilates - Concluído', GETDATE()),
    
    -- Semana passada
    (NEWID(), @Patient3Id, DATEADD(HOUR, 10, @LastWeek), DATEADD(HOUR, 11, @LastWeek), 3, 'RPG - Concluído', GETDATE()),
    (NEWID(), @Patient4Id, DATEADD(HOUR, 15, @LastWeek), DATEADD(HOUR, 16, @LastWeek), 2, 'Pilates - Cancelado', GETDATE());

PRINT '   ✓ 4 agendamentos passados criados';

PRINT '';

-- =============================================
-- 4. Resumo final
-- =============================================

PRINT '========================================';
PRINT 'RESUMO FINAL';
PRINT '========================================';

DECLARE @TotalPatients INT = (SELECT COUNT(*) FROM Patients);
DECLARE @TotalAppointments INT = (SELECT COUNT(*) FROM Appointments);
DECLARE @TodayAppointments INT = (SELECT COUNT(*) FROM Appointments WHERE CAST(Start AS DATE) = @Today);
DECLARE @FutureAppointments INT = (SELECT COUNT(*) FROM Appointments WHERE Start > GETDATE());

PRINT 'Total de Pacientes: ' + CAST(@TotalPatients AS VARCHAR(10));
PRINT 'Total de Agendamentos: ' + CAST(@TotalAppointments AS VARCHAR(10));
PRINT 'Agendamentos HOJE: ' + CAST(@TodayAppointments AS VARCHAR(10));
PRINT 'Agendamentos FUTUROS: ' + CAST(@FutureAppointments AS VARCHAR(10));

PRINT '';
PRINT '========================================';
PRINT 'Status dos Agendamentos:';
PRINT '========================================';
PRINT 'Status 0 (Agendado): ' + CAST((SELECT COUNT(*) FROM Appointments WHERE Status = 0) AS VARCHAR(10));
PRINT 'Status 1 (Confirmado): ' + CAST((SELECT COUNT(*) FROM Appointments WHERE Status = 1) AS VARCHAR(10));
PRINT 'Status 2 (Cancelado): ' + CAST((SELECT COUNT(*) FROM Appointments WHERE Status = 2) AS VARCHAR(10));
PRINT 'Status 3 (Concluído): ' + CAST((SELECT COUNT(*) FROM Appointments WHERE Status = 3) AS VARCHAR(10));

PRINT '';
PRINT '========================================';
PRINT '✓ População de dados concluída!';
PRINT '========================================';
PRINT '';
PRINT 'Próximos passos:';
PRINT '1. Execute a aplicação Blazor';
PRINT '2. Acesse /agenda';
PRINT '3. Veja os agendamentos nas visualizações Dia/Semana/Mês';
PRINT '';

-- =============================================
-- 5. Query de verificação (opcional)
-- =============================================

PRINT 'Agendamentos de HOJE:';
SELECT 
    CONVERT(VARCHAR(5), Start, 108) as Hora,
    p.FullName as Paciente,
    CASE Status
        WHEN 0 THEN 'Agendado'
        WHEN 1 THEN 'Confirmado'
        WHEN 2 THEN 'Cancelado'
        WHEN 3 THEN 'Concluído'
    END as Status,
    Notes as Observações
FROM Appointments a
INNER JOIN Patients p ON a.PatientId = p.Id
WHERE CAST(Start AS DATE) = @Today
ORDER BY Start;

GO
