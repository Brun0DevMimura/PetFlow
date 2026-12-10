# 🛡️ StudioFlow - Plano de Ação: Painel do Super Admin, Governança & Suporte Mobile

> **Documento Oficial de Especificação e Planejamento da Squad Ágil**  
> **Data de Atualização:** 09/10/2026  
> **Versão:** 3.0 — Expandido com Arquitetura Mobile-First para Suporte pelo Celular  
> **Branch de Desenvolvimento:** `feature/superadmin-mobile-support`  
> **Origem do Backlog:** [201 - StudioFlow Stage.md](file:///C:/Users/ELITEBOOK/Documents/Obsidian%20Vault/200%20-%20F%C3%A1brica%20(%C3%81rea%20de%20Neg%C3%B3cios)/201%20-%20StudioFlow%20Stage.md) (Seção 7 & Seção 6)  
> **Squad Envolvida:** Product Owner (PO), Tech Lead, DBA, Backend Dev, Frontend Dev, Security Engineer, DevOps e QA.

---

## 📌 1. Sumário Executivo & Diagnóstico

O StudioFlow possui uma base funcional de Super Admin em [SuperAdmin.razor](file:///c:/Users/ELITEBOOK/Documents/Projetos/StudioFlow/Studio_Flow/src/StudioFlow.Blazor/Pages/SuperAdmin.razor), [AuthController.cs](file:///c:/Users/ELITEBOOK/Documents/Projetos/StudioFlow/Studio_Flow/src/StudioFlow.Api/Controllers/AuthController.cs) e [AuditController.cs](file:///c:/Users/ELITEBOOK/Documents/Projetos/StudioFlow/Studio_Flow/src/StudioFlow.Api/Controllers/AuditController.cs).

Com o modelo operacional do fundador/suporte centrado em **atendimento ágil via smartphone**, o Super Admin precisa ser mais do que um painel de relatórios desktop: deve funcionar como uma **Central de Comando Tátil no Celular**, permitindo:
1. **Atender pelo WhatsApp com 1 toque:** Enviar links de reset de senha e cobrança sem copiar e colar nada manualmente.
2. **Navegação ergonômica com uma mão só:** Substituir tabelas horizontais por Cards Táteis e *Bottom Sheets* (gavetas inferiores estilo app nativo).
3. **Impersonate sem fricção no mobile:** Entrar na clínica do cliente pelo celular e retornar ao Super Admin instantaneamente via barra flutuante dedicada.
4. **Resolução proativa:** Enxergar erros HTTP 500 e telemetria da VPS em tempo real antes de o cliente reportar.
5. **Governança, Paywall e LGPD:** Automação de backups, carência amigável de 3 dias e exclusão segura em duas etapas com quarentena.

---

## 🎯 2. Matriz Geral de Entregas (19 Cards)

| Card ID | Atividade / Módulo | Responsáveis | Prioridade | Fase |
|---|---|---|---|---|
| **ADM-05** | **Revisão e Performance dos Logs de Auditoria (Índices & Paginação)** | Tech Lead / Backend / DBA | **Alta** | **Fase 1** |
| **ADM-02** | **Política de Retenção de Logs (Purga em Background no MySQL)** | Backend Dev / DBA | Baixa | **Fase 1** |
| **ADM-08** | **Central de Erros & Exceções em Tempo Real (*Live Error Tracker*)** | Backend / DevOps / QA | **Alta** | **Fase 1** |
| **ADM-01** | **Exclusão Segura de Estúdio (Trava em 2 Passos & Quarentena de 30d)** | Backend / Security / UI | **Alta** | **Fase 2** |
| **ADM-03** | **Rotina Automatizada de Backup MySQL (Cron VPS + Sync Local)** | DevOps / DBA | **Alta** | **Fase 2** |
| **ADM-09** | **Telemetria & Monitor de Saúde da VPS e Banco (*Server & DB Health*)** | DevOps / Backend / UI | Média | **Fase 2** |
| **ADM-14** | **Interface Mobile-First & Bottom Sheet de Ações Rápidas de Suporte** | Frontend Dev / UI / PO | **Crítica** | **Fase 3** |
| **ADM-15** | **Integração Direta com WhatsApp (Deep-Links & Templates Prontos)** | Frontend / PO | **Alta** | **Fase 3** |
| **ADM-16** | **Barra Flutuante de Retorno do Impersonate no Mobile (*Floating Exit Bar*)** | Frontend Dev / UI | **Alta** | **Fase 3** |
| **ADM-17** | **Chips Táteis de Filtro Rápido & Busca Instantânea no Celular** | Frontend Dev / UI | Média | **Fase 3** |
| **ADM-10** | **Kit de Suporte Rápido (Magic Link, Reset & Confirmação de E-mail)** | Backend / Security / UI | **Alta** | **Fase 3** |
| **ADM-06** | **Dashboard de Suporte, Churn & Experiência de Uso (Alertas Táteis)** | PO / Frontend / Backend | **Alta** | **Fase 3** |
| **ADM-07** | **Prontuário 360° & Auditoria Forense Completa do Paciente** | Backend / Security / DBA | Média | **Fase 3** |
| **ADM-11** | **Mensagens e Notificações In-App Segmentadas por Estúdio** | Frontend / Backend | Média | **Fase 3** |
| **ADM-04** | **Billing do SaaS StudioFlow (Planos, Faturamento Recorrente, MRR/ARR)** | Backend / DevOps / PO | **Alta** | **Fase 4** |
| **SEC-06** | **Middleware de Bloqueio por Vencimento (SaaS Paywall com Carência 3d)** | Security / Backend / UI | **Crítica** | **Fase 4** |
| **ADM-12** | **Termômetro de Adoção de Módulos & Radar de Upsell por Cota** | PO / Frontend / Backend | Média | **Fase 4** |
| **ADM-13** | **Exportação Gerencial Completa de Estúdios e Uso (CSV / Excel)** | Backend / Frontend | Baixa | **Fase 4** |
| **ADM-18** | **Atalho Standalone (PWA) & Sessão Segura para Celular do Admin** | Frontend / Security | Média | **Fase 4** |

---

## 🗺️ 3. Diagrama Visual da Arquitetura em 4 Fases

```mermaid
flowchart TD
    subgraph Fase 1: Governança, Logs & Observabilidade
        ADM05[ADM-05: Logs Paginados & Índices MySQL] --> ADM02[ADM-02: Purga Automática de Logs]
        ADM08[ADM-08: Live Error Tracker & Exceções 500]
    end

    subgraph Fase 2: Segurança Operacional & Telemetria
        ADM01[ADM-01: Exclusão Segura 2 Passos & Quarentena]
        ADM03[ADM-03: Cron Backup VPS & Sincronização Local]
        ADM09[ADM-09: Telemetria VPS / Conexões MySQL]
    end

    subgraph Fase 3: Suporte Mobile-First no Smartphone
        ADM14[ADM-14: Cards Mobile & Bottom Sheet de Ações]
        ADM15[ADM-15: Deep-Links WhatsApp com Templates]
        ADM16[ADM-16: Barra Flutuante de Retorno do Impersonate]
        ADM17[ADM-17: Chips Táteis de Filtro & Busca Rápida]
        ADM10[ADM-10: Magic Reset Link & Desbloqueio 1-Toque]
        ADM06[ADM-06: Radar de Churn & Clínicas em Risco]
        ADM07[ADM-07: Prontuário 360° do Paciente]
        ADM11[ADM-11: Notificações Segmentadas por Estúdio]
    end

    subgraph Fase 4: Monetização, Paywall & PWA
        ADM04[ADM-04: Billing & Planos SaaS] <--> SEC06[SEC-06: Paywall com Carência de 3 Dias]
        ADM12[ADM-12: Adoção de Features & Radar de Cota]
        ADM13[ADM-13: Exportação em CSV / Excel]
        ADM18[ADM-18: PWA Standalone & Biometria/Sessão Longa]
    end

    Fase 1 --> Fase 2 --> Fase 3 --> Fase 4
```

---

## 🛠️ 4. Detalhamento Técnico das Fases de Execução

---

### 🟢 FASE 1: Governança de Dados, Performance & Observabilidade de Erros
> **Foco:** Eliminar gargalos no MySQL, acelerar auditorias e identificar falhas da API antes de qualquer reclamação.

#### 1.1. ADM-05 — Revisão e Performance dos Logs de Auditoria
* **Modelagem & DBA:** Índices no MySQL (`IX_AuditLogs_TenantId_Timestamp` e `IX_AuditLogs_EntityName_EntityId`).
* **Backend (.NET 9):** DTO `AuditLogFilterDto` e endpoint `GET /api/audit/paged` com `PagedResultDto<AuditLogDto>`.
* **Frontend:** Tabela paginada (desktop) e lista expansível (mobile) com visualizador de *Diff* JSON (`OldValues` vs `NewValues`).

#### 1.2. ADM-02 — Política de Retenção de Logs (Purga em Background no MySQL)
* **Backend:** Expurgo em lote via `_context.AuditLogs.Where(l => l.Timestamp < cutoff).ExecuteDeleteAsync()`.
* **Background Service:** `AuditLogRetentionService : BackgroundService` rodando diariamente às 03:00 (UTC-3), retendo 30 dias configuráveis.

#### 1.3. ADM-08 — Central de Erros & Exceções em Tempo Real (*Live Error Tracker*)
* **Backend:** Middleware captura exceções 500 sem overhead e persiste na tabela `SystemExceptions` (Tenant, Usuário, Rota, Mensagem, StackTrace, Timestamp).
* **Frontend:** Aba **"Erros Recentes"** com badges de falhas nas últimas 24h e botão de 1 clique para reproduzir ou dar `Impersonate`.

---

### 🛡️ FASE 2: Segurança Operacional, Resiliência & Telemetria da VPS
> **Foco:** Proteção contra perda de dados, automação de backups e monitoramento de recursos da VPS.

#### 2.1. ADM-01 — Exclusão Segura de Estúdio (Trava em 2 Passos & Quarentena 30d)
* **Passo 1 (Quarentena 30 dias):** Inativação imediata (`Active = false`), revogação de tokens JWT (`ForceLogoutTenant`) e agendamento de expurgo (`ScheduledDeletionDate = Hoje + 30 dias`). Reversível com 1 toque.
* **Passo 2 (Hard-Delete Permanente):** Ação liberada apenas pós-quarentena com digitação obrigatória do desafio (*"CONFIRMAR EXCLUSAO DE [NOME]"*) + senha do Super Admin.

#### 2.2. ADM-03 — Rotina Automatizada de Backup MySQL (Cron VPS + Sync Local)
* **DevOps:** Script cron diário na VPS (`/usr/local/bin/backup-studioflow.sh`) às 02:00 com rotação de 7 dias.
* **Script Local:** `scripts/sync-vps-backup.ps1` para download e validação do backup com um único comando PowerShell.

#### 2.3. ADM-09 — Telemetria & Monitor de Saúde da VPS e Banco (*Server & DB Health*)
* **Métricas:** % de disco usado na VPS, conexões ativas no MySQL (`Threads_connected`), latência do endpoint `/healthz` e tags Docker ativas.
* **Frontend:** Micro-widgets compactos no topo do painel.

---

### 📱 FASE 3: Experiência Mobile-First, Suporte no Celular & Prontuário 360°
> **Foco:** Transformar o smartphone do administrador na ferramenta definitiva de atendimento rápido e combate ao churn.

#### 3.1. ADM-14 — Interface Mobile-First & Bottom Sheet de Ações Rápidas de Suporte
* **UX Adaptativa:** Em telas `< 768px`, substitui tabelas por **Cards Verticais Táteis** otimizados para toque com o polegar.
* **Bottom Sheet (Gaveta Inferior Nativa):** Ao tocar em um estúdio, abre uma gaveta deslizante inferior com ações diretas:
  * `[ 🚀 Entrar na Clínica (Impersonate) ]`
  * `[ 💬 Chamar no WhatsApp ]`
  * `[ 🔑 Copiar Link de Reset de Senha ]`
  * `[ 🔓 Desbloquear Conta ]`
  * `[ 💳 Regularizar / Alterar Plano ]`
  * `[ ⚠️ Pausar / Quarentena ]`

#### 3.2. ADM-15 — Integração Direta com WhatsApp (Deep-Links & Templates Prontos)
* **Funcionalidade:** Ao tocar no ícone do WhatsApp de qualquer estúdio ou profissional, abre o app nativo do WhatsApp (`wa.me/55...`) com texto contextual pronto:
  * **Reset de Senha:** *"Olá Dr(a). {Nome}, segue seu link seguro para criar uma nova senha no StudioFlow: {Link}"*
  * **Alerta de Vencimento/Carência:** *"Olá {Nome}, sua assinatura do StudioFlow está pendente. Segue a chave Pix para regularização: {ChavePix}"*
  * **Boas-Vindas:** *"Olá {Nome}, vi que seu estúdio foi ativado! Precisa de algum apoio para configurar sua grade?"*

#### 3.3. ADM-16 — Barra Flutuante de Retorno do Impersonate no Mobile (*Floating Exit Bar*)
* **Problema Resolvido:** Quando o admin acessa a clínica pelo celular via `Impersonate`, o menu da clínica esconde o Super Admin.
* **Componente:** Barra flutuante roxa e translúcida fixa no topo:
  * `🎧 Modo Suporte: {Nome da Clínica}` + Botão `[ ↩️ Encerrar e Voltar ao Super Admin ]`.

#### 3.4. ADM-17 — Chips Táteis de Filtro Rápido & Busca Instantânea no Celular
* **Barra de Chips Horizontais Deslizantes:**
  * `[ 🟢 Todos ]` `[ 🚨 Com Erros Recentes ]` `[ ⚠️ Em Risco (Churn) ]` `[ 💳 Vencendo / Carência ]` `[ 🆕 Novos (Trial) ]`
* **Busca Instantânea:** Input de pesquisa que filtra na digitação por Nome da Clínica, Dono, Telefone ou CPF.

#### 3.5. ADM-10 — Kit de Suporte Rápido (*Magic Reset Link, Desbloqueio e E-mail*)
* **Ações em 1 Toque:**
  * Gerar token temporário de redefinição de senha com validade de 24h.
  * Forçar confirmação de e-mail (`EmailConfirmed = true`) para destravar cadastros novos.
  * Resetar contadores de bloqueio por senha incorreta (`LockoutEnd = null`).

#### 3.6. ADM-06 — Dashboard de Suporte, Churn & Experiência de Uso (Alertas Táteis)
* **Radar de Churn:** Lista de clínicas sem agendamentos criados nos últimos 7 dias ou cujo admin não loga há mais de 10 dias.
* **Funil de Onboarding:** Indicadores visuais de quem completou o setup (Equipe? Pacientes? 1º agendamento?).

#### 3.7. ADM-07 — Prontuário 360° & Auditoria Forense Completa do Paciente
* **Timeline Forense no Celular:** Busca universal de pacientes exibindo em formato de feed cronológico:
  * Cadastro inicial (data, autor, IP).
  * Agendamentos (presenças, faltas, cancelamentos e reagendamentos).
  * Planos adquiridos e créditos de sessões.
  * Evoluções clínicas registradas.
  * Auditoria de alterações (`AuditLogs`).

#### 3.8. ADM-11 — Mensagens e Notificações In-App Segmentadas por Estúdio
* Disparo de avisos direcionados para um único estúdio ou globalmente (com opção de banner discreto ou modal bloqueante de leitura).

---

### 💳 FASE 4: Monetização, SaaS Paywall & Inteligência de Negócio
> **Foco:** Automatizar o faturamento das clínicas, proteger a receita e possibilitar o uso do Super Admin como PWA standalone.

#### 4.1. ADM-04 — Billing do SaaS StudioFlow (Planos, Faturamento Recorrente, MRR/ARR)
* Gestão dos planos `Starter` (até 2 usuários), `Pro` (até 5 usuários) e `Enterprise` (ilimitado).
* Métricas financeiras: **MRR** (Receita Recorrente Mensal), **ARR**, distribuição por plano e ticket médio.
* Gestão de preços individuais, descontos temporários e cupons diretamente no painel.

#### 4.2. SEC-06 — Middleware de Bloqueio por Vencimento (SaaS Paywall com Carência de 3 Dias)
* **Dias 1 a 3 pós-vencimento (Carência):** Acesso liberado com banner discreto avisando o vencimento.
* **Dia 4 em diante (Bloqueio Total):** Requisições interceptadas (HTTP 402) com tela de Paywall no Blazor contendo link de pagamento Pix/Cartão via Asaas. Desbloqueio 100% automático após confirmação de webhook.

#### 4.3. ADM-12 — Termômetro de Adoção de Módulos & Radar de Upsell por Cota
* Badges de adoção (Agenda, Financeiro, Anamnese, Evoluções) e alerta de clínicas com cota de usuários esgotada (`MaxUsers`) com botão de proposta de upgrade.

#### 4.4. ADM-13 — Exportação Gerencial Completa de Estúdios e Uso (CSV / Excel)
* Exportação em 1 clique da base de clientes para relatórios contábeis e Business Intelligence.

#### 4.5. ADM-18 — Atalho Standalone (PWA) & Sessão Segura para Celular do Admin
* Manifesto PWA para instalação como aplicativo na tela inicial do celular.
* Sessão persistente de longa duração para dispositivo móvel confiável com autenticação biométrica (WebAuthn / Biometria do aparelho).

---

## 📊 5. Cronograma e Entregas por Fase

| Fase | Foco Estratégico | Destaques da Entrega |
|---|---|---|
| **Fase 1** | **Governança, Performance & Erros** | Logs Paginados, Purga Automática no MySQL e Live Error Tracker |
| **Fase 2** | **Segurança & Telemetria VPS** | Exclusão em 2 Passos com Quarentena 30d, Backup Cron e Saúde da VPS |
| **Fase 3** | **Suporte Mobile-First no Celular** | Cards Táteis, Bottom Sheet, WhatsApp Deep-Link, Floating Exit Bar, Prontuário 360° |
| **Fase 4** | **Monetização & PWA** | Billing SaaS, Paywall com Carência 3d, Termômetro de Upsell e PWA Standalone |

---

## 🚀 6. Próximo Passo Operacional

Estamos na branch dedicada:
👉 **`feature/superadmin-mobile-support`**

A Squad iniciará a **Fase 1**:
1. Implementação dos índices no MySQL e DTO paginado em [AuditController.cs](file:///c:/Users/ELITEBOOK/Documents/Projetos/StudioFlow/Studio_Flow/src/StudioFlow.Api/Controllers/AuditController.cs) (**ADM-05**).
2. Implementação do `AuditLogRetentionService` em background (**ADM-02**).
3. Implementação da captura de exceções 500 no `GlobalExceptionHandler` e tela do Live Error Tracker (**ADM-08**).
