#!/bin/bash
# ==============================================================================
# PetFlow - Rotina Automatizada de Backup MySQL (VPS EasyPanel / Docker)
# Card ADM-03 | Squad DevOps & DBA
# ==============================================================================
# Agendamento recomendado no crontab da VPS (todos os dias às 02:00 BRT):
# 0 5 * * * /usr/local/bin/backup-petflow.sh >> /var/log/petflow_backup.log 2>&1
# ==============================================================================

set -eo pipefail

BACKUP_DIR="/var/backups/petflow"
TIMESTAMP=$(date +"%Y%m%d_%H%M%S")
BACKUP_FILENAME="petflow_backup_${TIMESTAMP}.sql.gz"
BACKUP_FILEPATH="${BACKUP_DIR}/${BACKUP_FILENAME}"
RETENTION_DAYS=7

# Configurações do Banco (ajuste conforme container ou variáveis de ambiente)
DB_HOST="${DB_HOST:-127.0.0.1}"
DB_PORT="${DB_PORT:-3306}"
DB_NAME="${DB_NAME:-PetFlowDb}"
DB_USER="${DB_USER:-root}"
DB_PASS="${DB_PASS:-d0tincVPSprim@ry0fallMySqlAdmServer}"

mkdir -p "${BACKUP_DIR}"
chmod 700 "${BACKUP_DIR}"

echo "======================================================="
echo "[$(date +"%Y-%m-%d %H:%M:%S")] Iniciando backup do PetFlow..."
echo "Destino: ${BACKUP_FILEPATH}"

# Executa dump com flags seguras para banco em produção sem travar leitura
mysqldump \
  --host="${DB_HOST}" \
  --port="${DB_PORT}" \
  --user="${DB_USER}" \
  --password="${DB_PASS}" \
  --single-transaction \
  --quick \
  --routines \
  --triggers \
  --default-character-set=utf8mb4 \
  "${DB_NAME}" | gzip -9 > "${BACKUP_FILEPATH}"

chmod 600 "${BACKUP_FILEPATH}"
FILE_SIZE=$(du -h "${BACKUP_FILEPATH}" | cut -f1)

echo "[$(date +"%Y-%m-%d %H:%M:%S")] Backup concluído com sucesso!"
echo "Tamanho do arquivo: ${FILE_SIZE}"

# Rotação: remove dumps com mais de 7 dias
echo "[$(date +"%Y-%m-%d %H:%M:%S")] Executando rotação de backups (> ${RETENTION_DAYS} dias)..."
find "${BACKUP_DIR}" -name "petflow_backup_*.sql.gz" -type f -mtime +${RETENTION_DAYS} -delete

# Mantém um link simbólico para o backup mais recente (facilita sync local)
ln -sf "${BACKUP_FILEPATH}" "${BACKUP_DIR}/latest_backup.sql.gz"

echo "[$(date +"%Y-%m-%d %H:%M:%S")] Rotina finalizada com sucesso!"
echo "======================================================="
