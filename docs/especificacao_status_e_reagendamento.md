# StudioFlow - Especificação: Status de Agendamento, Faltas e Reagendamento

> **Data:** 04/09/2026  
> **Contexto:** Alinhamento técnico e de regras de negócio entre a Squad Ágil (PO, Tech Lead, DBA, Frontend) e o Product Manager.

---

## 📌 Sumário Executivo

Este documento consolida a discussão sobre:
1. **Identificação e rastreabilidade de pacientes reagendados** no StudioFlow.
2. **Inclusão e refinamento dos novos status de agendamento:**
   * **Falta** (*Absent / No-Show*)
   * **Não Concluído** (*Incomplete / Not Completed*)
   * **Reagendado** (*Rescheduled*)
3. **Impacto financeiro e operacional:** consumo de créditos/sessões nos pacotes (`PatientPlan.UsedSessions`), liberação de horários na grade e apresentação visual no Blazor.

---

## 1. Como Identificar que um Paciente foi Reagendado?

### 1.1 Cenários de Negócio (Pilates & Fisioterapia)
* **Remarcação de Horário (Troca de Slot):** O paciente apenas transferiu a mesma aula de terça às 14h para quinta às 16h.
* **Reposição de Aula (Makeup Session):** O aluno cancelou com a devida antecedência e ganhou o direito a uma reposição dentro do prazo de validade (ex: 30 dias).

### 1.2 Comparativo Técnico de Abordagens

| Abordagem | Como funciona | Prós | Contras | Veredito da Squad |
| :--- | :--- | :--- | :--- | :--- |
| **A) Rastreabilidade Direta no `Appointment`** | Adiciona `OriginalStart`, `RescheduledCount` e `RescheduledAt` no próprio registro. | ⚡ **Altíssima performance**, sem joins no EF Core, compatível com o Drag & Drop existente. | Guarda apenas o primeiro e o último horário modificado. | 🏆 **Mais Recomendada (Pragmática & Eficiente)** |
| **B) Auto-relacionamento (Imutável)** | Agendamento antigo vira `Canceled`/`Rescheduled` e cria-se um novo com `RescheduledFromId`. | Mantém a vaga liberada visível no histórico da grade. | Duplica linhas no banco e exige tratamento cuidadoso no consumo de planos. | Boa para estúdios com política rígida de reposição. |
| **C) Tabela de Histórico (`AppointmentHistory`)** | Cada modificação grava um log detalhado em tabela dedicada. | Auditoria clínica 100% fiel de todas as alterações. | Requer queries adicionais (`Include`) para renderizar badges no calendário. | Recomendada como auditoria complementar. |

> ⚠️ **Aviso sobre o `AuditLog` existente:** O StudioFlow já possui a tabela `AuditLogs`, mas ela armazena JSONs para compliance de segurança. Fazer parse de JSON em lote no calendário degradaria a performance das consultas.

### 1.3 Modelagem Sugerida para Rastreio Direto
Na entidade `Appointment`:
```csharp
public class Appointment
{
    // ... campos existentes ...

    // Rastreio de Reagendamento
    public DateTime? OriginalStart { get; set; }     // Data/hora original da 1ª marcação
    public DateTime? RescheduledAt { get; set; }     // Data/hora da última remarcação
    public int RescheduledCount { get; set; } = 0;   // Contador de remarcações
    public string? RescheduleReason { get; set; }    // Motivo opcional informado
    
    public bool IsRescheduled => RescheduledCount > 0;
}
```

---

## 2. Novos Status de Agendamento e Regras de Negócio

### 2.1 Ciclo de Vida dos Agendamentos

```mermaid
stateDiagram-v2
    [*] --> Scheduled: Agendado
    Scheduled --> Confirmed: Paciente confirma presença
    Scheduled --> Canceled: Desmarcou com antecedência
    Scheduled --> Rescheduled: Remarcado para outro horário
    
    Confirmed --> Completed: Compareceu e concluiu (Consome sessão)
    Confirmed --> Absent: Faltou sem aviso (Consome sessão)
    Confirmed --> Incomplete: Intercorrência/Imprevisto (NÃO consome sessão)
```

---

### 2.2 Detalhamento dos Status

#### 🔴 1. Falta (`Absent` / `NoShow`)
* **Conceito:** O paciente estava agendado/confirmado, o estúdio e o profissional reservaram o horário, mas o paciente **não compareceu e não avisou** no prazo limite de tolerância.
* **Impacto no Pacote (`PatientPlan`):** ⚡ **DESCONTA DA SESSÃO** (`UsedSessions++`). O paciente perde o direito à aula porque gerou ociosidade de horário.
* **Benefício de Gestão:** Cálculo automático da taxa de *No-Show* e identificação de alunos descompromissados.

#### 🟡 2. Não Concluído (`Incomplete` / `NotCompleted`)
* **Conceito:** A sessão não foi finalizada por motivos alheios à má-fé do paciente:
  * *Intercorrência clínica:* Aluno passou mal durante o atendimento (dor aguda, queda de pressão, tontura).
  * *Falha operacional:* Falta de energia elétrica, aparelho danificado, emergência do instrutor/fisioterapeuta.
  * *Cancelamento justificado em cima da hora:* Emergência médica comprovada por atestado.
* **Impacto no Pacote (`PatientPlan`):** 🛡️ **NÃO DESCONTA DA SESSÃO** (o crédito do aluno permanece intacto).
* **Regra Recomendada:** Exigir preenchimento de justificativa/observação ao selecionar esse status.

#### 🔵 3. Reagendado (`Rescheduled`)
* **Conceito:** A aula foi remarcada ou está aguardando reposição.
* **Impacto no Pacote (`PatientPlan`):** 🛡️ **NÃO DESCONTA DA SESSÃO**. O desconto só ocorrerá quando a sessão remarcada for realizada (`Completed`) ou se o paciente faltar à reposição (`Absent`).

---

### 2.3 Matriz de Impacto e Cores do Sistema (Estilo Oficial StudioFlow)

Para garantir **100% de consistência visual**, as cores e gradientes já em produção no sistema foram preservadas integralmente, e criamos gradientes exclusivos e harmoniosos para os 3 novos status:

| Status | Desconta Sessão? | Grade | Gradiente CSS Oficial (Cards da Agenda) | Badge Tailwind (Tabelas/Listas) |
| :--- | :---: | :---: | :--- | :--- |
| **Agendado** (`Scheduled`) | ❌ Não | 🔒 Ocupada | `linear-gradient(135deg, #3B82F6 0%, #2563EB 100%)` *(Atual - Azul)* | `bg-blue-100 text-blue-700 border-blue-200` |
| **Aguardando Confirmação** (`AwaitingConfirmation`) | ❌ Não | 🔒 Ocupada | `linear-gradient(135deg, #F59E0B 0%, #D97706 100%)` *(Atual - Âmbar)* | `bg-orange-100 text-orange-700 border-orange-200` |
| **Confirmado** (`Confirmed`) | ❌ Não | 🔒 Ocupada | `linear-gradient(135deg, #10B981 0%, #059669 100%)` *(Atual - Verde)* | `bg-green-100 text-green-700 border-green-200` |
| **Cancelado** (`Canceled`) | ❌ Não | 🔓 Livre | `linear-gradient(135deg, #EF4444 0%, #DC2626 100%)` *(Atual - Vermelho)* | `bg-red-100 text-red-700 border-red-200` |
| **Concluído** (`Completed`) | ✅ **SIM** | 🔒 Histórico | `linear-gradient(135deg, #64748B 0%, #4B5563 100%)` *(Atual - Slate/Cinza)* | `bg-slate-100 text-slate-700 border-slate-200` |
| **Pós-Venda** (`PostSales`) | — | — | `linear-gradient(135deg, #EC4899 0%, #DB2777 100%)` *(Atual - Rosa)* | `bg-pink-100 text-pink-700 border-pink-200` |
| 🆕 **Falta** (`Absent`) | ✅ **SIM** | 🔒 Histórico | `linear-gradient(135deg, #991B1B 0%, #7F1D1D 100%)` *(Novo - Vinho/Bordô)* | `bg-rose-100 text-rose-900 border-rose-300` |
| 🆕 **Não Concluído** (`Incomplete`) | ❌ Não | 🔒 Histórico | `linear-gradient(135deg, #8B5CF6 0%, #6D28D9 100%)` *(Novo - Violeta/Púrpura)* | `bg-purple-100 text-purple-700 border-purple-200` |
| 🆕 **Reagendado** (`Rescheduled`) | ❌ Não | 🔓 Livre/Badge | `linear-gradient(135deg, #06B6D4 0%, #0891B2 100%)` *(Novo - Ciano/Turquesa)* | `bg-cyan-100 text-cyan-800 border-cyan-200` |

#### Implementação CSS (Adição ao `Index.razor` e Views do Calendário):
```css
/* Status Atuais Mantidos */
.status-scheduled { background: linear-gradient(135deg, #3B82F6 0%, #2563EB 100%) !important; color: white !important; }
.status-awaiting  { background: linear-gradient(135deg, #F59E0B 0%, #D97706 100%) !important; color: white !important; }
.status-confirmed { background: linear-gradient(135deg, #10B981 0%, #059669 100%) !important; color: white !important; }
.status-canceled  { background: linear-gradient(135deg, #EF4444 0%, #DC2626 100%) !important; color: white !important; }
.status-completed { background: linear-gradient(135deg, #64748B 0%, #4B5563 100%) !important; color: white !important; }
.status-postsales { background: linear-gradient(135deg, #EC4899 0%, #DB2777 100%) !important; color: white !important; }

/* Novos Status Adicionados */
.status-absent      { background: linear-gradient(135deg, #991B1B 0%, #7F1D1D 100%) !important; color: white !important; } /* Vinho Profundo */
.status-incomplete  { background: linear-gradient(135deg, #8B5CF6 0%, #6D28D9 100%) !important; color: white !important; } /* Violeta Clínico */
.status-rescheduled { background: linear-gradient(135deg, #06B6D4 0%, #0891B2 100%) !important; color: white !important; } /* Ciano Dinâmico */
```

## 3. Dinâmicas de Operação para "Reagendado" (Para Definição)

A squad mapeou três modelos de operação para o estúdio:

1. **Modelo A (Mover na Grade - Drag & Drop / Edição Simples):**
   * Ao mudar o horário no calendário, a sessão existente assume o novo dia/hora e recebe `RescheduledCount++`. O horário antigo fica imediatamente livre para novos agendamentos.
2. **Modelo B (Preservação de Histórico na Grade):**
   * O horário original permanece visível na grade com o status `Reagendado` (com visual transparente/riscado e ícone 🔄), e um novo registro é gerado na nova data.
3. **Modelo C (Banco de Reposições Pendentes):**
   * Quando o paciente desmarca com antecedência, a sessão vira `Reagendado (Pendente de Reposição)`. Uma aba lateral lista todos os alunos com direito a reposição para facilitar o encaixe em horários vagos.

---

## 4. Próximos Passos de Implementação (Roadmap Técnico)

1. **Domain:**
   * Atualizar o enum `AppointmentStatus` em `StudioFlow.Domain.Entities.Appointment.cs`.
   * Adicionar campos de rastreamento (`OriginalStart`, `RescheduledCount`, `RescheduledAt`, `RescheduleReason`).
2. **Infrastructure / Database:**
   * Criar Migration do Entity Framework Core (`AddAppointmentStatusAndRescheduleFields`).
   * Atualizar o método `UpdateAsync` do `AppointmentService.cs` para incrementar sessões em `Completed` e `Absent`, e estornar caso o status seja alterado para outro.
3. **Blazor / UI:**
   * Adicionar as novas opções no `AppointmentDialog.razor`.
   * Registrar os novos seletores CSS (`.status-absent`, `.status-incomplete`, `.status-rescheduled`) em `Index.razor`.
   * Adicionar os novos itens na Legenda do Calendário (`legend` em `Index.razor`).
   * Atualizar as cores e badges em `DayView.razor`, `WeekView.razor`, `MonthView.razor` e `Home.razor`.
   * Adicionar tooltip informativo quando `IsRescheduled == true`.
