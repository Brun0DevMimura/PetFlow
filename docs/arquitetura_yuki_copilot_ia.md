# 🤖 Especificação Técnica & Arquitetural: Yuki Copilot (Chat Multimodal In-App)

> **Documento de Referência Oficial (Anti-Alucinação para Agentes de IA / Squad StudioFlow)**  
> **Última Atualização:** 11/11/2026  
> **Cards Relacionados no Backlog:** `AI-01`, `AI-02`, `AI-03`, `AI-04` (Substitui `INT-01` Google Calendar e a nota preliminar `ADM-09`)

---

## 🎯 1. Visão Geral e Decisão Arquitetural

O **Yuki Copilot** é o assistente inteligente multimodal (**Texto, Voz e Imagem**) **100% nativo dentro da aplicação Web/PWA (`StudioFlow.Blazor` + `StudioFlow.Api`)**, projetado exclusivamente para auxiliar o **Fisioterapeuta / Instrutor de Pilates / Gestor da Clínica** durante a rotina operacional.

### Por que NÃO usar WhatsApp para o Agente e NÃO usar Google Calendar?
1. **Risco Zero de Banimento (Meta):** O fisioterapeuta não conecta o WhatsApp dele a APIs não-oficiais (QR Code) e não corre risco de perder o número da clínica.
2. **Custo Zero de Mensageria:** Toda a comunicação entre o profissional e o Yuki Copilot ocorre via HTTPS/WebSockets dentro do próprio PWA já autenticado.
3. **Consciência de Contexto da Tela (`Route & Entity Context`):** Diferente do WhatsApp, o chat nativo sabe em qual rota (`/schedule`, `/patients/{id}`, `/finance`) o usuário está posicionado no momento do comando.
4. **Respostas Visuais com Confirmação (`Human-in-the-Loop`):** Ações de escrita (agendar, remarcar, registrar evolução, baixar pagamento) renderizam **Micro-Cards Interativos de Confirmação** na tela do chat antes ou logo após a execução.

---

## 🛡️ 2. Regras Invioláveis de Segurança & Guardrails (Anti-Alucinação)

Qualquer implementação futura dos cards `AI-01` a `AI-04` **DEVE** obedecer estritamente às 6 diretrizes abaixo:

1. **PROIBIDO Text-to-SQL ou Queries Dinâmicas:**
   - A LLM **jamais** deve gerar código SQL ou expressões LINQ dinâmicas.
   - Toda leitura ou escrita de dados deve ocorrer exclusivamente via **Function Calling / Tool Calling fortemente tipado em C#**, invocando os serviços de aplicação existentes (`IAppointmentService`, `IPatientService`, `IPlanService`, `IPaymentService`, `IAnamnesisService`).
2. **Isolamento Multi-Tenant Absoluto (`SEC-05`):**
   - O `TenantId` e o `UserId` **NUNCA** devem ser recebidos como parâmetros vindos do prompt da LLM.
   - Eles devem ser extraídos exclusivamente do token JWT autenticado via `ICurrentUserService` no `CopilotController` / `CopilotService`.
3. **Padrão `Human-in-the-Loop` (Proposta ➔ Confirmação para Ações Críticas):**
   - Para operações que alteram o estado do sistema (criar/cancelar agendamento, salvar evolução clínica, confirmar baixa de pagamento, cadastrar paciente), a Tool da IA deve operar em modo **`Preview/Proposal`** (retornando um payload estruturado `CopilotActionProposalDto`) OU exigir o clique do usuário no botão **`[Confirmar Ação]`** renderizado no card do chat no Blazor.
   - Exceção permitida: Consultas de leitura (`GET` de agenda do dia, resumo de anamnese, lista de inadimplentes) são executadas imediatamente.
4. **Minimização de Dados Sensíveis (LGPD Art. 11):**
   - Ao enviar dados clínicos (anamnese, evoluções) para a API externa do modelo (ex: Google Gemini 2.5 Flash ou OpenAI `gpt-4o-mini`), **NÃO enviar** CPF, RG, endereço residencial ou e-mail do paciente no prompt. Enviar apenas o `Primeiro Nome` (ou identificador interno de sessão), idade e o texto estritamente clínico.
5. **Responsabilidade Ética (COFFITO / CREF):**
   - O System Prompt deve instruir expressamente que a IA **não emite diagnósticos médicos/fisioterapêuticos definitivos** e **não substitui o julgamento clínico do profissional**. Todo texto de evolução ou resumo de exame gerado pela IA é apresentado como **rascunho editável** para validação do fisioterapeuta.
6. **Limites de Upload Multimodal:**
   - **Áudio:** Máximo de `120 segundos` por gravação (`<= 5 MB`, formatos `audio/webm`, `audio/mp4`, `audio/ogg` ou `audio/wav`).
   - **Imagem:** Máximo de `5 MB` por imagem (compressão client-side no navegador para máx. `1600px` de largura/altura em `image/jpeg` ou `image/webp` antes do envio para a API).

---

## 🏗️ 3. Arquitetura de Camadas no StudioFlow

```mermaid
flowchart LR
    subgraph Blazor ["StudioFlow.Blazor (PWA / Web)"]
        UI["YukiCopilotWidget.razor\n(Drawer Desktop / Fullscreen Mobile)"]
        Audio["copilotMedia.js\n(MediaRecorder + Image Compress)"]
        Context["CopilotContextState\n(Rota Atual + PatientId Ativo)"]
    end

    subgraph API ["StudioFlow.Api & Infrastructure"]
        Ctrl["CopilotController\n(/api/copilot/chat)"]
        Quota["AiQuotaValidator\n(Valida Cota do Tenant)"]
        Orchestrator["YukiCopilotService\n(Gemini 2.5 Flash / OpenAI SDK)"]
        Tools["CopilotToolExecutor\n(Function Calling C#)"]
    end

    subgraph DomainServices ["Application Services (Com TenantId via JWT)"]
        Apt["IAppointmentService"]
        Pat["IPatientService"]
        Fin["IPaymentService / IPlanService"]
        Ana["IAnamnesisService"]
    end

    UI --> Audio
    UI --> Context
    UI -->|POST Multipart/JSON + JWT| Ctrl
    Ctrl --> Quota
    Quota --> Orchestrator
    Orchestrator <-->|Tool Calls Tipadas| Tools
    Tools --> Apt
    Tools --> Pat
    Tools --> Fin
    Tools --> Ana
```

---

## 📦 4. Detalhamento Técnico por Card do Backlog

### 🔹 `AI-01` — Widget de Chat Multimodal (Yuki Copilot) & Motor de Function Calling (Agenda e Pacientes)

#### Escopo Backend (`StudioFlow.Shared`, `StudioFlow.Application`, `StudioFlow.Infrastructure`, `StudioFlow.Api`):
1. **DTOs em `src/StudioFlow.Shared/DTOs/Copilot/CopilotDtos.cs`:**
   - `CopilotChatRequestDto`:
     - `string? Message` (Texto digitado pelo fisioterapeuta)
     - `string? CurrentRoute` (ex: `/schedule`, `/patients/guid`)
     - `Guid? ActivePatientId` (Se o usuário estiver visualizando a ficha de um paciente específico)
     - `List<CopilotHistoryMessageDto> History` (Últimas 6 mensagens da sessão atual para manter contexto curto e barato)
   - `CopilotChatResponseDto`:
     - `string ReplyText` (Resposta em Markdown enxuto)
     - `string? TranscribedAudioText` (Caso a entrada tenha sido voz, exibe o que foi compreendido)
     - `List<CopilotActionCardDto> ActionCards` (Cards interativos para confirmação ou atalho direto)
     - `int RemainingMonthlyQuota` (Saldo restante de comandos de IA da clínica no mês)
   - `CopilotActionCardDto`:
     - `string ActionType` (`CreateAppointment`, `RescheduleAppointment`, `CompleteWithEvolution`, `ConfirmPayment`, `SaveAnamnesisSummary`, `NavigateTo`)
     - `string Title` e `string Subtitle`
     - `string PayloadJson` (Dados já validados prontos para execução quando o fisioterapeuta clicar em `[Confirmar]`)
     - `bool IsExecuted` (Se já foi executado ou aguarda confirmação)
2. **Catálogo Inicial de Ferramentas (`Tools` do Modelo em `YukiCopilotService.cs`):**
   - `get_today_schedule(DateTime? date)`: Retorna os agendamentos do dia (`IAppointmentService.GetByDateRangeAsync`), destacando presenças, faltas e horários livres.
   - `search_patient_info(string nameOrPhone)`: Busca pacientes (`IPatientService`) e retorna dados básicos, plano ativo (`UsedSessions / TotalSessions`) e status financeiro.
   - `propose_create_appointment(Guid patientId, DateTime startTime, int durationMinutes, bool isRecurring)`: Verifica conflitos de horário e retorna um `CopilotActionCardDto` pronto para o fisioterapeuta confirmar a criação.
   - `propose_reschedule_appointment(Guid appointmentId, DateTime newStartTime)`: Verifica disponibilidade e retorna card de confirmação de reagendamento.
3. **Escopo Frontend (`StudioFlow.Blazor`):**
   - Criar `src/StudioFlow.Blazor/Components/Copilot/YukiCopilotWidget.razor` integrado ao `MainLayout.razor`.
   - **No Desktop:** Botão flutuante elegante no canto inferior direito (`bottom-6 right-6`) e atalho `Ctrl+K` abrindo um *Slide-Over Drawer* lateral de `420px` de largura sem bloquear a visão da grade.
   - **No Mobile:** Ícone de acesso rápido abrindo um modal/drawer em tela cheia com *safe-area* para teclado virtual.
   - **Chips Rápidos Contextuais:** Sugestões em 1 toque como `"📅 Minha agenda de hoje"`, `"⚠️ Alunos sem horário futuro"`, `"💵 Pendentes do mês"`.

---

### 🔹 `AI-02` — Evolução Clínica por Voz & Briefing Inteligente Pré-Aula

#### Escopo Técnico:
1. **Captura de Áudio no Navegador (`wwwroot/js/copilotMedia.js`):**
   - Utilizar a API padrão `navigator.mediaDevices.getUserMedia({ audio: true })` e `MediaRecorder` gravando em `audio/webm;codecs=opus` (ou `audio/mp4` no iOS Safari).
   - Contador visual de tempo de gravação (`00:00 / 02:00`), animação de ondas sonoras (waveform CSS) e botão de cancelar/enviar.
   - Adicionar também um botão de microfone rápido **direto dentro do modal de Nova Evolução Clínica** na ficha do paciente (`Patients/Details` / modal de paciente), além do chat global.
2. **Processamento Multimodal de Voz + Estruturação Clínica:**
   - O áudio gravado é enviado para `POST /api/copilot/voice-evolution` (ou `POST /api/copilot/chat` com anexo de áudio).
   - O modelo transcreve o áudio do fisioterapeuta e estrutura o texto no formato clínico limpo:
     - **Exercícios / Aparelhos Utilizados:** (ex: Reformer, Cadillac, Chair, Solo)
     - **Conduta e Resposta do Paciente:** (ex: Mobilidade escapular, sem queixa álgica)
     - **Observações para a Próxima Sessão:** (ex: Progredir carga de mola)
   - Gera o `CopilotActionCardDto` do tipo `CompleteWithEvolution` que, ao ser confirmado pelo fisioterapeuta:
     1. Marca o agendamento do dia daquele paciente como `AppointmentStatus.Completed` (se houver aula agendada no dia).
     2. Salva o registro em `PatientRecords` (`IPatientService.AddRecordAsync`).
3. **Briefing Instantâneo Pré-Aula (`GET /api/copilot/patient-briefing/{patientId}`):**
   - Lê as respostas de `AnamnesisResponses` + as últimas 5 `PatientRecords` (evoluções) do paciente.
   - Retorna em até 3 tópicos curtos: **Queixa Principal / Restrições (Red Flags)**, **O que foi feito na última aula** e **Foco sugerido para hoje**.

---

### 🔹 `AI-03` — Visão Computacional: Leitura de Laudos/Exames, Fichas de Papel e Comprovantes PIX

#### Escopo Técnico:
1. **Captura e Compressão de Imagem (`wwwroot/js/copilotMedia.js`):**
   - Input `<input type="file" accept="image/*" capture="environment" />` permitindo abrir diretamente a câmera traseira no celular ou escolher da galeria/computador.
   - Redimensionamento automático via HTML5 `<canvas>` no navegador antes do upload (máximo `1600px`, qualidade JPEG `0.80`), garantindo upload em menos de 1 segundo mesmo no 4G.
2. **Três Modos de Visão no `YukiCopilotService`:**
   - **Modo 1 — Leitura de Exame / Laudo Médico (Ressonância, Raio-X, Encaminhamento):**
     - Extrai os achados clínicos relevantes do laudo fotografado e gera um Card de Confirmação para anexar o resumo estruturado na **Anamnese / Prontuário** do paciente selecionado.
   - **Modo 2 — Digitalização de Ficha de Papel (Onboarding de Clínicas):**
     - Lê uma foto de ficha cadastral/evolução antiga em papel e preenche automaticamente um `CopilotActionCardDto` para criar/atualizar o cadastro do paciente (`CreatePatientDto`) ou adicionar histórico clínico.
   - **Modo 3 — Leitura de Comprovante de Pagamento (PIX / Transferência):**
     - Extrai `Valor (R$)`, `Data` e `Nome do Pagador` da imagem do comprovante.
     - Cruza com as parcelas `Pending` ou `Overdue` do mês atual em `Payments` e apresenta o Card: **`[Confirmar Baixa de R$ X,XX — Paciente Y]`**.

---

### 🔹 `AI-04` — Governança, Auditoria de Custos e Cota de IA por Plano no Super Admin

#### Escopo Técnico (`Domain`, `Infrastructure`, `SaaSController`, `SuperAdmin.razor`):
1. **Entidade de Auditoria e Consumo (`AiUsageLog.cs`):**
   - Campos: `Id`, `TenantId`, `UserId`, `FeatureType` (`ChatText`, `VoiceEvolution`, `PatientBriefing`, `VisionDocument`, `VisionPayment`), `InputTokens`, `OutputTokens`, `EstimatedCostUsd`, `CreatedAt`.
2. **Controle de Cota por Plano (`SubscriptionPlans.cs` e `Tenant.cs`):**
   - Adicionar propriedade `MonthlyAiCreditsLimit` no `Tenant` (ou derivada do plano com possibilidade de override manual pelo Super Admin):
     - **Trial:** `30 requisições IA` (para o fisioterapeuta experimentar e se encantar no período de teste).
     - **Starter:** `0` (ou `20 requisições/mês` como degustação para incentivar upgrade ao Pro).
     - **Pro:** `300 requisições/mês`.
     - **Enterprise:** `1.500 requisições/mês`.
3. **Painel no Super Admin (`SaaSBillingTab.razor` / `SuperAdmin.razor`):**
   - Exibir o consumo de IA de cada clínica (`X / 300 créditos IA usados no mês`) e o custo estimado em centavos de dólar/real.
   - Quando uma clínica atingir 100% da cota de IA no plano `Starter` ou `Pro`, exibir um card amigável dentro do `YukiCopilotWidget` com botão de **Upgrade de Plano via WhatsApp Comercial do StudioFlow** (Radar de Upsell `ADM-12`).

---

## ⚙️ 5. Configuração de Ambiente (`appsettings.json` / Variáveis Docker)

Para evitar hardcode de chaves ou modelos, a configuração no `StudioFlow.Api` deve seguir o padrão:

```json
"AiCopilot": {
  "Provider": "Gemini",
  "ModelName": "gemini-2.5-flash",
  "ApiKey": "DEFINIDO_VIA_ENV_VAR_AI_COPILOT_API_KEY",
  "MaxAudioSeconds": 120,
  "MaxImageSizeMb": 5,
  "MaxHistoryMessages": 6
}
```

