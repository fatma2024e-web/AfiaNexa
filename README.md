# AfiaNexa

<p align="center">
  <img src="wwwroot/images/afianexa-logo.svg" alt="AfiaNexa Logo" width="300"/>
</p>

<p align="center">
  <img src="https://readme-typing-svg.demolab.com?font=Inter&weight=600&size=22&pause=1000&color=16A6A1&center=true&vCenter=true&width=650&lines=Healthcare%2C+Without+Boundaries.;Connecting+Care.+Empowering+Decisions.;Smarter+Healthcare+Coordination." alt="Animated typing"/>
</p>

<p align="center">
  An AI-powered healthcare coordination platform designed to connect medical records, emergency care, and hospital referrals through one unified experience.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/ASP.NET%20Core-512BD4?style=for-the-badge&logo=dotnet&logoColor=white"/>
  <img src="https://img.shields.io/badge/C%23-239120?style=for-the-badge&logo=csharp&logoColor=white"/>
  <img src="https://img.shields.io/badge/Python-3776AB?style=for-the-badge&logo=python&logoColor=white"/>
  <img src="https://img.shields.io/badge/AI-Powered-16A6A1?style=for-the-badge"/>
  <img src="https://img.shields.io/badge/Status-Academic%20Prototype-blue?style=for-the-badge"/>
</p>

---

## About AfiaNexa

AfiaNexa is an academic healthcare technology prototype that explores how hospitals can coordinate patient information, emergency workflows, and referrals through a secure, unified platform.

The project focuses on improving access to relevant medical history during emergency situations while supporting structured communication between healthcare facilities.

## Key Features

- **Unified Medical Records:** Access and review patient medical history within authorized hospital boundaries.
- **Emergency QR Access:** Retrieve a limited emergency medical summary using an opaque QR token.
- **Unidentified Patient Workflow:** Create temporary emergency cases and support identity verification and safe record linking.
- **Hospital Referrals:** Manage referral workflows and control which patient information is shared.
- **Break-Glass Access:** Support controlled emergency access with mandatory justification and audit logging.
- **Audit Logging:** Maintain traceable records of important system activities.
- **AI Assistant:** Ask operational and knowledge-based questions in Arabic and English.
- **Role-Based Access Control:** Apply permissions according to user roles and hospital scope.

## System Architecture

```mermaid
flowchart TD
    A[Healthcare Staff] --> B[AfiaNexa Web Application]
    B --> C[Authentication & RBAC]
    B --> D[Medical Records]
    B --> E[Emergency Management]
    B --> F[Referral Management]
    B --> G[Audit Logging]
    B --> H[AI Assistant]
    H --> I[Python RAG Service]
    I --> J[Local LLM - Ollama]
    D --> K[(Application Database)]
    E --> K
    F --> K
    G --> K
```

## Technology Stack

| Layer | Technologies |
|---|---|
| Backend | ASP.NET Core, C# |
| Frontend | Razor Pages, HTML, CSS, JavaScript, Bootstrap |
| Database | SQLite, Entity Framework Core |
| AI & RAG | Python, Ollama, Qwen, EmbeddingGemma |
| Security | ASP.NET Core Identity, Role-Based Access Control |

## AI Assistant

AfiaNexa includes a local AI assistant designed to support healthcare staff with:

- Knowledge-base question answering.
- Operational queries about system workflows.
- Arabic and English interactions.
- Context-aware responses with access restrictions.
- Guardrails against unsupported clinical advice and prompt injection.

## Project Scope & Safety

This repository contains an academic prototype using fictional hospitals and synthetic data only.

- No real patient records are used.
- The hospitals are fictional virtual facilities.
- The platform is not connected to real hospital systems.
- The prototype is not intended for clinical diagnosis or treatment.
- It is not a production-ready medical system.

## Getting Started

### Prerequisites

- .NET SDK compatible with the project.
- Python (for the AI assistant service).
- Ollama (for local AI inference).

### Run the Web Application

```bash
git clone https://github.com/fatma2024e-web/AfiaNexa.git
cd AfiaNexa
dotnet restore
dotnet run
```

Open the local URL displayed in your terminal.

### Run the AI Assistant

The AI assistant requires its Python service, Ollama, and the configured local models to be running separately.

Refer to the project documentation and configuration before starting the service.

## Roadmap

- [x] Core healthcare workflows
- [x] Hospital-level access isolation
- [x] Emergency QR workflow
- [x] Referral management
- [x] Audit logging
- [x] AI knowledge assistant
- [x] Operational AI queries
- [x] AfiaNexa visual identity
- [x] Public demo deployment
- [x] Further performance optimization
- [ ] Expanded testing and documentation

## Author

**Fatma Ebrahem Soliman**

Computer Science Student | Healthcare Technology & AI Enthusiast

<p align="center">
  <b>AfiaNexa — Healthcare, Without Boundaries.</b>
</p>
