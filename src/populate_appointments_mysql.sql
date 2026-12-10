-- =============================================
-- Script para Popular Agenda com Dados de Exemplo
-- StudioFlow - MySQL Version (SIMPLIFICADO)
-- =============================================

-- Usar o banco de dados
USE StudioFlowDb;

SELECT '========================================' as '';
SELECT 'Iniciando população de dados de teste' as '';
SELECT '========================================' as '';
SELECT '' as '';

-- =============================================
-- 1. Limpar dados antigos
-- =============================================

SELECT '1. Limpando dados antigos...' as '';

-- Desabilitar safe mode e foreign key checks
SET SQL_SAFE_UPDATES = 0;
SET FOREIGN_KEY_CHECKS = 0;

DELETE FROM Appointments;
DELETE FROM Patients;

-- Reabilitar
SET FOREIGN_KEY_CHECKS = 1;
SET SQL_SAFE_UPDATES = 1;

SELECT '   ✓ Dados antigos removidos' as '';
SELECT '' as '';

-- =============================================
-- 2. Criar pacientes de teste
-- =============================================

SELECT '2. Criando pacientes...' as '';

INSERT INTO Patients (Id, FullName, Email, Phone, BirthDate, Address, Active, CreatedAt)
VALUES 
    (UUID(), 'Maria Silva', 'maria.silva@email.com', '(11) 98765-4321', '1985-03-15', 'Rua das Flores, 123', 1, NOW()),
    (UUID(), 'João Santos', 'joao.santos@email.com', '(11) 98765-4322', '1990-07-22', 'Av. Paulista, 456', 1, NOW()),
    (UUID(), 'Ana Costa', 'ana.costa@email.com', '(11) 98765-4323', '1988-11-30', 'Rua Augusta, 789', 1, NOW()),
    (UUID(), 'Pedro Oliveira', 'pedro.oliveira@email.com', '(11) 98765-4324', '1992-05-18', 'Rua Consolação, 321', 1, NOW()),
    (UUID(), 'Carla Mendes', 'carla.mendes@email.com', '(11) 98765-4325', '1987-09-25', 'Av. Rebouças, 654', 1, NOW());

-- Pegar os IDs dos pacientes criados
SET @Patient1Id = (SELECT Id FROM Patients WHERE Email = 'maria.silva@email.com');
SET @Patient2Id = (SELECT Id FROM Patients WHERE Email = 'joao.santos@email.com');
SET @Patient3Id = (SELECT Id FROM Patients WHERE Email = 'ana.costa@email.com');
SET @Patient4Id = (SELECT Id FROM Patients WHERE Email = 'pedro.oliveira@email.com');
SET @Patient5Id = (SELECT Id FROM Patients WHERE Email = 'carla.mendes@email.com');

SELECT '   ✓ 5 pacientes criados com sucesso!' as '';
SELECT '' as '';

-- =============================================
-- 3. Criar agendamentos de teste
-- =============================================

SELECT '3. Criando agendamentos de teste...' as '';

-- Data base: hoje
SET @Today = CURDATE();

-- Agendamentos para HOJE
SELECT '   Criando agendamentos para HOJE...' as '';

INSERT INTO Appointments (Id, PatientId, Start, End, Status, Notes, CreatedAt)
VALUES 
    -- Manhã
    (UUID(), @Patient1Id, DATE_ADD(@Today, INTERVAL 8 HOUR), DATE_ADD(@Today, INTERVAL 9 HOUR), 1, 'Fisioterapia - Sessão inicial', NOW()),
    (UUID(), @Patient2Id, DATE_ADD(DATE_ADD(@Today, INTERVAL 9 HOUR), INTERVAL 30 MINUTE), DATE_ADD(DATE_ADD(@Today, INTERVAL 10 HOUR), INTERVAL 30 MINUTE), 1, 'Pilates - Aula em grupo', NOW()),
    (UUID(), @Patient3Id, DATE_ADD(@Today, INTERVAL 11 HOUR), DATE_ADD(@Today, INTERVAL 12 HOUR), 0, 'Avaliação postural', NOW()),
    
    -- Tarde
    (UUID(), @Patient4Id, DATE_ADD(@Today, INTERVAL 14 HOUR), DATE_ADD(@Today, INTERVAL 15 HOUR), 1, 'RPG - Reeducação postural', NOW()),
    (UUID(), @Patient5Id, DATE_ADD(DATE_ADD(@Today, INTERVAL 15 HOUR), INTERVAL 30 MINUTE), DATE_ADD(DATE_ADD(@Today, INTERVAL 16 HOUR), INTERVAL 30 MINUTE), 0, 'Pilates - Individual', NOW()),
    (UUID(), @Patient1Id, DATE_ADD(@Today, INTERVAL 17 HOUR), DATE_ADD(@Today, INTERVAL 18 HOUR), 1, 'Fisioterapia - Continuação', NOW());

SELECT '   ✓ 6 agendamentos criados para HOJE' as '';

-- Agendamentos para AMANHÃ
SELECT '   Criando agendamentos para AMANHÃ...' as '';

SET @Tomorrow = DATE_ADD(@Today, INTERVAL 1 DAY);

INSERT INTO Appointments (Id, PatientId, Start, End, Status, Notes, CreatedAt)
VALUES 
    (UUID(), @Patient2Id, DATE_ADD(@Tomorrow, INTERVAL 8 HOUR), DATE_ADD(@Tomorrow, INTERVAL 9 HOUR), 0, 'Pilates - Matinal', NOW()),
    (UUID(), @Patient3Id, DATE_ADD(@Tomorrow, INTERVAL 10 HOUR), DATE_ADD(@Tomorrow, INTERVAL 11 HOUR), 0, 'Fisioterapia', NOW()),
    (UUID(), @Patient4Id, DATE_ADD(@Tomorrow, INTERVAL 14 HOUR), DATE_ADD(@Tomorrow, INTERVAL 15 HOUR), 0, 'RPG', NOW()),
    (UUID(), @Patient5Id, DATE_ADD(@Tomorrow, INTERVAL 16 HOUR), DATE_ADD(@Tomorrow, INTERVAL 17 HOUR), 0, 'Pilates - Tarde', NOW());

SELECT '   ✓ 4 agendamentos criados para AMANHÃ' as '';

-- Agendamentos para ESTA SEMANA
SELECT '   Criando agendamentos para ESTA SEMANA...' as '';

SET @Day2 = DATE_ADD(@Today, INTERVAL 2 DAY);
SET @Day3 = DATE_ADD(@Today, INTERVAL 3 DAY);
SET @Day4 = DATE_ADD(@Today, INTERVAL 4 DAY);

INSERT INTO Appointments (Id, PatientId, Start, End, Status, Notes, CreatedAt)
VALUES 
    -- Dia +2
    (UUID(), @Patient1Id, DATE_ADD(@Day2, INTERVAL 9 HOUR), DATE_ADD(@Day2, INTERVAL 10 HOUR), 0, 'Fisioterapia', NOW()),
    (UUID(), @Patient2Id, DATE_ADD(@Day2, INTERVAL 11 HOUR), DATE_ADD(@Day2, INTERVAL 12 HOUR), 0, 'Pilates', NOW()),
    (UUID(), @Patient3Id, DATE_ADD(@Day2, INTERVAL 15 HOUR), DATE_ADD(@Day2, INTERVAL 16 HOUR), 0, 'Avaliação', NOW()),
    
    -- Dia +3
    (UUID(), @Patient4Id, DATE_ADD(@Day3, INTERVAL 8 HOUR), DATE_ADD(@Day3, INTERVAL 9 HOUR), 0, 'RPG', NOW()),
    (UUID(), @Patient5Id, DATE_ADD(@Day3, INTERVAL 10 HOUR), DATE_ADD(@Day3, INTERVAL 11 HOUR), 0, 'Pilates', NOW()),
    (UUID(), @Patient1Id, DATE_ADD(@Day3, INTERVAL 14 HOUR), DATE_ADD(@Day3, INTERVAL 15 HOUR), 0, 'Fisioterapia', NOW()),
    
    -- Dia +4
    (UUID(), @Patient2Id, DATE_ADD(@Day4, INTERVAL 9 HOUR), DATE_ADD(@Day4, INTERVAL 10 HOUR), 0, 'Pilates', NOW()),
    (UUID(), @Patient3Id, DATE_ADD(@Day4, INTERVAL 16 HOUR), DATE_ADD(@Day4, INTERVAL 17 HOUR), 0, 'Fisioterapia', NOW());

SELECT '   ✓ 8 agendamentos criados para ESTA SEMANA' as '';

-- Agendamentos para PRÓXIMA SEMANA
SELECT '   Criando agendamentos para PRÓXIMA SEMANA...' as '';

SET @NextWeek = DATE_ADD(@Today, INTERVAL 7 DAY);

INSERT INTO Appointments (Id, PatientId, Start, End, Status, Notes, CreatedAt)
VALUES 
    (UUID(), @Patient1Id, DATE_ADD(@NextWeek, INTERVAL 8 HOUR), DATE_ADD(@NextWeek, INTERVAL 9 HOUR), 0, 'Fisioterapia', NOW()),
    (UUID(), @Patient2Id, DATE_ADD(@NextWeek, INTERVAL 10 HOUR), DATE_ADD(@NextWeek, INTERVAL 11 HOUR), 0, 'Pilates', NOW()),
    (UUID(), @Patient3Id, DATE_ADD(@NextWeek, INTERVAL 14 HOUR), DATE_ADD(@NextWeek, INTERVAL 15 HOUR), 0, 'RPG', NOW()),
    (UUID(), @Patient4Id, DATE_ADD(@NextWeek, INTERVAL 16 HOUR), DATE_ADD(@NextWeek, INTERVAL 17 HOUR), 0, 'Pilates', NOW());

SELECT '   ✓ 4 agendamentos criados para PRÓXIMA SEMANA' as '';

-- Agendamentos PASSADOS (para histórico)
SELECT '   Criando agendamentos PASSADOS (histórico)...' as '';

SET @Yesterday = DATE_ADD(@Today, INTERVAL -1 DAY);
SET @LastWeek = DATE_ADD(@Today, INTERVAL -7 DAY);

INSERT INTO Appointments (Id, PatientId, Start, End, Status, Notes, CreatedAt)
VALUES 
    -- Ontem (concluídos)
    (UUID(), @Patient1Id, DATE_ADD(@Yesterday, INTERVAL 9 HOUR), DATE_ADD(@Yesterday, INTERVAL 10 HOUR), 3, 'Fisioterapia - Concluído', NOW()),
    (UUID(), @Patient2Id, DATE_ADD(@Yesterday, INTERVAL 14 HOUR), DATE_ADD(@Yesterday, INTERVAL 15 HOUR), 3, 'Pilates - Concluído', NOW()),
    
    -- Semana passada
    (UUID(), @Patient3Id, DATE_ADD(@LastWeek, INTERVAL 10 HOUR), DATE_ADD(@LastWeek, INTERVAL 11 HOUR), 3, 'RPG - Concluído', NOW()),
    (UUID(), @Patient4Id, DATE_ADD(@LastWeek, INTERVAL 15 HOUR), DATE_ADD(@LastWeek, INTERVAL 16 HOUR), 2, 'Pilates - Cancelado', NOW());

SELECT '   ✓ 4 agendamentos passados criados' as '';

SELECT '' as '';

-- =============================================
-- 4. Resumo final
-- =============================================

SELECT '========================================' as '';
SELECT 'RESUMO FINAL' as '';
SELECT '========================================' as '';

SELECT CONCAT('Total de Pacientes: ', COUNT(*)) as '' FROM Patients;
SELECT CONCAT('Total de Agendamentos: ', COUNT(*)) as '' FROM Appointments;
SELECT CONCAT('Agendamentos HOJE: ', COUNT(*)) as '' FROM Appointments WHERE DATE(Start) = @Today;
SELECT CONCAT('Agendamentos FUTUROS: ', COUNT(*)) as '' FROM Appointments WHERE Start > NOW();

SELECT '' as '';
SELECT '========================================' as '';
SELECT 'Status dos Agendamentos:' as '';
SELECT '========================================' as '';

SELECT CONCAT('Status 0 (Agendado): ', COUNT(*)) as '' FROM Appointments WHERE Status = 0;
SELECT CONCAT('Status 1 (Confirmado): ', COUNT(*)) as '' FROM Appointments WHERE Status = 1;
SELECT CONCAT('Status 2 (Cancelado): ', COUNT(*)) as '' FROM Appointments WHERE Status = 2;
SELECT CONCAT('Status 3 (Concluído): ', COUNT(*)) as '' FROM Appointments WHERE Status = 3;

SELECT '' as '';
SELECT '========================================' as '';
SELECT '✓ População de dados concluída!' as '';
SELECT '========================================' as '';
SELECT '' as '';
SELECT 'Próximos passos:' as '';
SELECT '1. Execute a aplicação Blazor' as '';
SELECT '2. Acesse /agenda' as '';
SELECT '3. Veja os agendamentos nas visualizações Dia/Semana/Mês' as '';
SELECT '' as '';

-- =============================================
-- 5. Query de verificação
-- =============================================

SELECT 'Agendamentos de HOJE:' as '';

SELECT 
    TIME_FORMAT(Start, '%H:%i') as Hora,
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
WHERE DATE(Start) = @Today
ORDER BY Start;
