# 🔍 Estudo Técnico (`INT-01`): Google Calendar Sync como Contingência

> **Status:** Concluído (Estudo Técnico — Onda 7)  
> **Autor:** Squad StudioFlow / meufis.io (Tech Lead)

## 1. Situação Atual no Código
O projeto **já possui** a implementação base de sincronização unidirecional/leitura com Google Calendar:
- `src/StudioFlow.Infrastructure/Services/GoogleCalendarService.cs`
- `src/StudioFlow.Api/Controllers/IntegrationsController.cs`
- `src/StudioFlow.Domain/Entities/UserIntegration.cs`
- Chamadas em `AppointmentService` (`CreateAsync`, `UpdateAsync`, `DeleteAsync`, `GetByDateRangeAsync`) com fallback silencioso caso o profissional não tenha conectado a conta Google.

## 2. Avaliação como Camada de Contingência
| Critério | Avaliação |
|---|---|
| **Valor em caso de queda da VPS** | **Alto** — se o sistema ficar temporariamente fora do ar, o fisioterapeuta ainda visualiza os horários do dia no app nativo do Google Calendar no celular. |
| **Atrito de OAuth / Verificação Google** | **Médio/Alto** — em produção pública, o Google exige verificação do app OAuth (escopo sensível `calendar.events`), o que leva 2–4 semanas e requer vídeo de demonstração e política de privacidade no domínio oficial (`meufis.io`). |
| **Impacto na Performance** | **Atenção** — `GetByDateRangeAsync` hoje consulta eventos do Google por usuário; recomenda-se manter a sincronização **apenas de escrita (push one-way: meufis.io ➔ Google Calendar)** em modo contingência, evitando lentidão na leitura da agenda. |

## 3. Recomendação Arquitetural
1. **Manter o código atual preservado** como feature opt-in por profissional em Configurações.
2. **Após a Onda 8 (domínio `meufis.io` publicado + Política de Privacidade no ar):** submeter o OAuth Consent Screen do Google para verificação oficial.
3. **Modo Contingência Recomendado:** ativar somente **espelhamento de saída (One-Way Push)** — criar/atualizar/remover eventos no Google Calendar de forma assíncrona (via Hangfire/fila em background) para zero impacto na latência da agenda.
