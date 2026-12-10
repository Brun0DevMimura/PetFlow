# Briefing Estratégico & Prompt Mestre — Landing Page StudioFlow (Adaptive Kinetic System)

> **Entregável Oficial (`UI-05` — Onda 8)**  
> **Marca Atual:** **StudioFlow** *(arquitetura White-Label/Brand-Token pronta para transição imediata para `meufis.io` ou `eufis.io` assim que o naming final for batido)*  
> **Direção Estética Aprovada:** **Adaptive Kinetic Instrument (v6)** — *Anti-IA Aesthetic*, superfícies esculpidas, visores OLED de alto contraste, física elástica de molas Reformer a 60fps e Motor Camaleão de **8 Paletas Curadas + Seletor Livre**.

---

## 1. Posicionamento Comercial & Anti-Clichê (PO + `cine-site-briefing`)

- **Público-Alvo Primário:** Gestores e proprietários de Estúdios de Pilates, Clínicas de Fisioterapia Ortopédica/Esportiva, Saúde da Mulher e Fisioterapeutas Home Care.
- **Problema Real no Balcão:** Softwares médicos tradicionais parecem planilhas cinzentas dos anos 2000; templates modernos gerados por IA parecem todos iguais (gradientes roxos genéricos, emojis em excesso, ilustrações stock sem alma). No intervalo de 3 minutos entre um aluno no Reformer e uma rota Home Care, o profissional precisa de **leitura periférica instantânea, toque tátil sem erro e evolução por voz em 15 segundos**.
- **Tese Visual ("Instrumento Biomecânico Adaptativo"):** O sistema se comporta como um equipamento clínico suíço/escandinavo de precisão que **absorve as cores e a atmosfera de cada estúdio** (do Pilates Boutique orgânico em linho e matcha até a clínica esportiva em titânio ou dark mode executivo).

---

## 2. Sistema de 8 Paletas Curadas (Motor Camaleão por Tenant)

Persistido nativamente em `Tenant.PrimaryColor` e `Tenant.SecondaryColor` + `ClientSettingsService`:

1. **Titanium Kinetic (Padrão):** Fundo `#EAECEF`, Visor `#0E1117`, Primária `#FF4D1C`, Secundária `#10B981` — *Esportivo & Alta Precisão*.
2. **Matcha & Linho:** Fundo `#F2EFE9`, Visor `#111E17`, Primária `#2E7D5B`, Secundária `#D99B52` — *Pilates Clássico & Orgânico*.
3. **Quartzo & Ameixa:** Fundo `#F6F0F4`, Visor `#1B101E`, Primária `#C84B82`, Secundária `#8B5CF6` — *Saúde da Mulher & Gestantes*.
4. **Oceano Clínico:** Fundo `#EBF1F6`, Visor `#0A1524`, Primária `#0284C7`, Secundária `#0D9488` — *Ortopedia & Reabilitação*.
5. **Terracota & Areia:** Fundo `#F5EFE8`, Visor `#211510`, Primária `#D9532F`, Secundária `#6B8E4E` — *Arquitetônico Solar & Acolhedor*.
6. **Íris & Seda:** Fundo `#F0EEF8`, Visor `#131026`, Primária `#5B3DF5`, Secundária `#F43F5E` — *Posturologia & Studio Moderno*.
7. **Obsidian Pro (Dark):** Fundo `#090B10`, Superfície `#12151E`, Primária `#7C5CFF`, Secundária `#12E88C` — *Dark Mode Integral Neon*.
8. **Esmeralda & Ouro (Dark Luxury):** Fundo `#09100D`, Superfície `#111B16`, Primária `#10B981`, Secundária `#EAB308` — *Clínica Prime & Longevidade*.

---

## 3. Arquitetura de Capítulos da Landing Page (`LandingPage.razor`)

1. **Dock Superior Interativo:** Identidade StudioFlow + **Seletor ao vivo das 8 Paletas** (o visitante experimenta a personalização da sua clínica antes mesmo do cadastro) + CTAs diretos (`Entrar` / `Testar 30 Dias Grátis`).
2. **Capítulo 1 — Palco Reformer 60fps (`kineticLanding.js`):** `<canvas>` com 7 cordas elásticas governadas pela Lei de Hooke reagindo ao cursor/toque na cor primária escolhida, respeitando `prefers-reduced-motion`.
3. **Capítulo 2 — Simulador Vivo do Chrono-Balcão:** Vitrine interativa na própria Landing Page alternando turnos (*Pico Manhã*, *Ritmo Tarde*, *Fechamento 96%*) com cálculo real de Home Care (km) e comissões automáticas por profissional.
4. **Capítulo 3 — Engenharia Clínica de Ponta a Ponta:** Bento Grid assimétrico destacando Multi-Profissional & Comissões (`Onda 5`), Copilot IA Multimodal por Voz/Visão (`Onda 6`), Notificações Push/Aniversários (`Onda 7`) e Contratos Digitais SHA-256 + PDV.
5. **Capítulo 4 — Planos Transparentes & Conversão Direta:** `Starter (R$ 97/mês)`, `Pro (R$ 197/mês — Destaque Visor OLED)` e `Enterprise (R$ 347/mês)` com 30 dias grátis sem fidelidade.

---

## 4. Prompt Reutilizável de Geração / Evolução Futura

```text
Atue como Principal Design Engineer (emil-design-eng + impeccable + cine-site-factory).
Construa/evolua uma Landing Page SaaS de alta conversão para o StudioFlow (plataforma de gestão para estúdios de Pilates, Fisioterapia e Home Care) seguindo a estética "Adaptive Kinetic Instrument":
- Zero clichês visuais de IA (proibido gradientes roxo/ciano genéricos, excesso de emojis ou fotos stock artificiais).
- Superfícies táteis esculpidas (--sf-surface) sobre matriz pontilhada técnica (--sf-bg) contrastando com visores escuros tipo OLED (--sf-visor).
- Tipografia Inter com numeração tabular (tabular-nums) e hierarquia editorial firme (-0.04em nos títulos).
- Física interativa a 60fps em HTML5 <canvas> simulando cordas/molas de Pilates Reformer (Lei de Hooke) tintadas dinamicamente por CSS Custom Properties (--sf-primary-rgb), respeitando prefers-reduced-motion: reduce.
- Seletor interativo de 8 atmosferas de cores no cabeçalho que transforma toda a página em tempo real (incluindo modos claros arquitetônicos e Dark Mode).
- Seções obrigatórias: Hero com malha elástica, Simulador interativo de Agenda de Balcão Multi-Profissional + Home Care + Comissões, Bento de IA por Voz/Visão, e Tabela de Preços transparente (Starter R$97, Pro R$197, Enterprise R$347 com 30 dias grátis).
```
