# WealthFlow — Project Instructions

This file contains permanent development rules for all agents and tools working on this project.

---

## 1. Project Purpose

- WealthFlow is a demonstration banking and wealth-management web application.
- It is a final-year/pre-joining assessment project.
- Use synthetic data only. Never use real customer or banking data.

## 2. Technology

- **Backend:** ASP.NET Core Web API using C#.
- **Frontend:** React with Vite and Tailwind CSS.
- **Database:** PostgreSQL with Entity Framework Core.
- **Authentication:** ASP.NET Core Identity and JWT.
- **AI:** Gemini API through a separate service abstraction.
- Use a modular monolith. Do not create microservices.

## 3. Development Rules

- Follow `docs/architecture.md` as the primary architecture reference.
- Do not change the approved architecture without asking the developer first.
- Build one feature at a time.
- Do not implement the entire application in one task.
- Before modifying files, explain the task and list the files you intend to create or modify.
- Prefer readable, understandable code over clever or unnecessarily complex code.
- Use meaningful names and appropriate error handling.
- Do not create unnecessary abstractions or overengineer the project.
- Do not claim that a feature or test works unless it has actually been implemented and verified.

## 4. Security Rules

- Roles are **Customer**, **Admin** and **SupportAgent**.
- New public registrations must always receive the Customer role.
- Customers must only access their own applications, tickets, profile and KYC documents.
- Admin and SupportAgent permissions must be enforced on the backend.
- Never expose private KYC files through public URLs.
- Never store API keys, passwords or JWT secrets in source code.
- Validate all incoming data and uploaded files.
- Do not send sensitive customer information or KYC documents to Gemini.

## 5. Banking Rules

- Seed exactly four initial products: **Savings Account**, **Personal Loan**, **Credit Card** and **Fixed Deposit**.
- Implement the application lifecycle:
  `Draft → Submitted → UnderReview → DocumentsRequested → UnderReview → Approved or Rejected`.
- Record application status history for every transition.
- Generate notifications when relevant application events occur.
- Do not allow invalid status transitions.

## 6. AI Rules

- AI must not independently approve or reject applications.
- AI-generated responses and recommendations must be grounded in retrieved project policy information.
- Use synthetic policy documents for RAG.
- Clearly distinguish mock/demo recommendations from actual financial advice.
- Provide a fallback when Gemini is unavailable.
- Do not fabricate eligibility, interest rates, fees or banking policies.

## 7. UI Rules

- Use a restrained navy, teal and warm off-white visual theme.
- Make the application look like a realistic banking product.
- Avoid generic AI-generated dashboard designs, unnecessary gradients and fake metrics.
- Include proper loading, error, empty and success states.
- Ensure responsive layouts.

## 8. Testing Rules

- Build and test each feature before moving to the next.
- Test authorization and customer data isolation.
- Test both successful and unsuccessful scenarios.
- Run backend and frontend builds after relevant changes.

## 9. Workflow

- **Antigravity** is the primary implementation assistant.
- **GitHub Copilot** is used for explaining code and smaller coding tasks.
- **Codex** is used for independent code reviews and security reviews.
- Keep changes limited to the requested task.
- Do not overwrite existing working code without explaining why.

