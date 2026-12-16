# WealthFlow — Architecture & Implementation Plan (v3)

> This document includes historical design proposals. See the [project guide](../PROJECT_GUIDE.md) for the implemented behavior. Submitted applications are read-only for customers. Staff resume review after a document request. The current build uses local private storage, native OpenAPI and Scalar in Development. Cloud deployment remains separate.

## 1. System Architecture

### Overview

WealthFlow follows a **modular monolithic** architecture. The backend is a single ASP.NET Core Web API organized into logical modules (Banking, Identity, AI Support, Documents). The frontend is a standalone React SPA. Both are independently deployable.

```mermaid
flowchart TD
    subgraph Client["Frontend — React SPA"]
        UI["React + Tailwind CSS"]
        AuthCtx["Auth Context (JWT)"]
        API_Client["Axios HTTP Client"]
    end

    subgraph Backend["Backend — ASP.NET Core Web API"]
        subgraph Identity["Module: Identity"]
            AuthCtrl["AuthController"]
            AuthSvc["AuthService"]
            IdentityEF["ASP.NET Core Identity + JWT"]
        end

        subgraph Banking["Module: Banking"]
            AppCtrl["ApplicationController"]
            ProdCtrl["ProductController"]
            AppSvc["ApplicationService"]
            NotifSvc["NotificationService"]
        end

        subgraph Documents["Module: Documents"]
            DocCtrl["DocumentController"]
            DocSvc["DocumentService"]
            FileStore["IFileStorageService"]
        end

        subgraph AISupport["Module: AI Support"]
            TicketCtrl["TicketController"]
            AISvc["AIService"]
            GeminiClient["Gemini API Client"]
        end

        Middleware["Auth Middleware / Exception Handler / Request Logging"]
    end

    subgraph DataLayer["Data Layer"]
        EFCore["Entity Framework Core"]
        PgSQL[("PostgreSQL")]
    end

    subgraph External["External Services"]
        FileBackend["File Storage (Local or S3)"]
        Gemini["Google Gemini API (Free Tier)"]
    end

    UI --> API_Client
    API_Client -->|HTTPS + JWT| Middleware
    Middleware --> AuthCtrl
    Middleware --> AppCtrl
    Middleware --> ProdCtrl
    Middleware --> DocCtrl
    Middleware --> TicketCtrl

    AuthSvc --> IdentityEF
    AppSvc --> EFCore
    DocSvc --> FileStore
    AISvc --> GeminiClient

    FileStore --> FileBackend
    GeminiClient --> Gemini
    EFCore --> PgSQL
    IdentityEF --> PgSQL
```

### Key Architectural Decisions

| Decision | Rationale |
|---|---|
| Modular monolith, not microservices | Solo 10-day project; a single deployable unit reduces operational complexity while modules keep code organized |
| ASP.NET Core Identity for auth | Built-in user management, password hashing, role management; avoids reinventing security |
| JWT bearer tokens | Stateless auth suitable for SPA + API separation |
| `IFileStorageService` abstraction for KYC documents | `LocalFileStorageService` for development and testing (zero external dependency); `S3FileStorageService` for production when free AWS access is confirmed. Both enforce private storage, ownership checks, and file validation |
| Gemini API for AI features (free tier) | Assessment requirement; isolated behind `IAIService` interface; graceful degradation when quota is exhausted or the service is unavailable |
| PostgreSQL | Chosen for its strong relational integrity, ACID compliance and mature tooling with EF Core — a good fit for financial data with strict consistency requirements |
| Thin controllers, service layer | Business logic is testable independently of HTTP concerns |
| Zero-cost constraint | All external services must operate within free tiers; no paid upgrades required to run the assessment |

### Request Flow

```mermaid
sequenceDiagram
    participant U as User (Browser)
    participant R as React SPA
    participant A as API Gateway / Middleware
    participant C as Controller
    participant S as Service
    participant D as Database
    participant E as External (FileStorage / Gemini)

    U->>R: User action
    R->>A: HTTP request + JWT
    A->>A: Validate JWT, extract claims
    A->>C: Route to controller
    C->>S: Call service method
    S->>D: Query / persist via EF Core
    S->>E: Call external service (if needed)
    E-->>S: Response
    S-->>C: Return result / DTO
    C-->>A: HTTP response
    A-->>R: JSON response
    R-->>U: Update UI
```

---

## 2. Cost & Dependency Table

> [!CAUTION]
> Every external service must operate within its free tier. If a service's free allocation is exhausted or unavailable, the application must continue functioning for all non-dependent features.

| Service | Free Tier / Plan | Limits & Restrictions | Account Required | Fallback if Unavailable |
|---|---|---|---|---|
| **PostgreSQL hosting** | Neon free tier (or Supabase free tier) | Neon: 0.5 GB storage, 1 project, auto-suspend after 5 min inactivity. Supabase: 500 MB, 2 projects | Yes (email signup) | Local PostgreSQL for development |
| **Backend hosting** | Render free tier (or Railway trial credits) | Render: 750 hours/month, spins down after 15 min inactivity, ~50s cold start. Railway: \$5 trial credit | Yes (GitHub OAuth) | Run locally with `dotnet run` |
| **Frontend hosting** | Vercel free tier (or Netlify free) | Vercel: 100 GB bandwidth/month, 1 build at a time. Netlify: 100 GB bandwidth, 300 build min/month | Yes (GitHub OAuth) | Serve `dist/` from any static host or locally |
| **Google Gemini API** | Google AI Studio free tier | Rate limits vary by model and project; no guaranteed SLA | Yes (Google account) | AI panel shows "AI unavailable" message; manual ticket handling continues |
| **AWS S3** | AWS Free Tier (12-month new account) or existing credits | 5 GB storage, 20K GET, 2K PUT requests/month for 12 months; requires credit card on file | Yes (AWS account with payment method) | Use `LocalFileStorageService` — files stored on server filesystem |
| **GitHub** | Free tier | Unlimited public/private repos, 500 MB packages, 2000 CI minutes/month | Yes (email signup) | — (required for version control) |

### Cost Principles

1. **No paid services.** Every dependency must work within its free allocation for the assessment duration.
2. **Local-first development.** The application runs fully on `localhost` with local PostgreSQL and `LocalFileStorageService` — no cloud dependency required for development or testing.
3. **Cloud deployment is a demonstration**, not a production requirement. If a free tier is exhausted, the application is still reviewable locally.
4. **Gemini free-tier quotas may cause intermittent failures.** The AI module handles this gracefully — the rest of the application is unaffected.
5. **No real customer data or real KYC documents** are sent to any external API. Only synthetic/demo data is used.

---

## 3. Database ER Diagram

```mermaid
erDiagram
    AspNetUsers ||--o| CustomerProfile : "has"
    AspNetUsers ||--o{ SupportTicket : "creates"
    AspNetUsers ||--o{ Notification : "receives"

    CustomerProfile ||--o{ Application : "submits"
    CustomerProfile ||--o{ Document : "uploads"

    Application }o--|| Product : "applies for"
    Application ||--o{ ApplicationStatusHistory : "tracks"
    Application ||--o{ Document : "attached to"

    SupportTicket ||--o{ TicketMessage : "contains"
    SupportTicket ||--o| AISummary : "has"
    AISummary ||--o{ NextBestAction : "recommends"

    AspNetUsers {
        uuid Id PK
        string Email
        string UserName
        string PasswordHash
        string PhoneNumber
    }

    CustomerProfile {
        uuid Id PK
        uuid UserId FK
        string FirstName
        string LastName
        date DateOfBirth
        string AddressLine1
        string AddressLine2
        string City
        string State
        string PostalCode
        string Country
        string EmploymentStatus
        decimal AnnualIncome
        datetime CreatedAt
        datetime UpdatedAt
    }

    Product {
        uuid Id PK
        string Name
        string Code
        string Description
        string Category
        bool IsActive
        datetime CreatedAt
    }

    Application {
        uuid Id PK
        uuid CustomerProfileId FK
        uuid ProductId FK
        string Status
        string ReferenceNumber
        decimal RequestedAmount
        string Purpose
        string AdminNotes
        uuid ReviewedByUserId
        datetime SubmittedAt
        datetime ReviewedAt
        datetime CreatedAt
        datetime UpdatedAt
    }

    ApplicationStatusHistory {
        uuid Id PK
        uuid ApplicationId FK
        string FromStatus
        string ToStatus
        uuid ChangedByUserId FK
        string Remarks
        datetime ChangedAt
    }

    Document {
        uuid Id PK
        uuid CustomerProfileId FK
        uuid ApplicationId FK
        string DocumentType
        string FileName
        string StorageKey
        string ContentType
        long FileSizeBytes
        string VerificationStatus
        uuid VerifiedByUserId
        datetime UploadedAt
        datetime VerifiedAt
    }

    SupportTicket {
        uuid Id PK
        uuid CreatedByUserId FK
        uuid AssignedToUserId FK
        string Subject
        string Category
        string Priority
        string Status
        string Sentiment
        datetime CreatedAt
        datetime UpdatedAt
        datetime ResolvedAt
    }

    TicketMessage {
        uuid Id PK
        uuid TicketId FK
        uuid SenderUserId FK
        string Content
        bool IsAIDraft
        datetime SentAt
    }

    AISummary {
        uuid Id PK
        uuid TicketId FK
        string Summary
        string SentimentLabel
        string SentimentExplanation
        string SuggestedResponse
        datetime GeneratedAt
    }

    NextBestAction {
        uuid Id PK
        uuid AISummaryId FK
        int SortOrder
        string Action
        string Reason
        string Priority
    }

    Notification {
        uuid Id PK
        uuid UserId FK
        string Title
        string Message
        string Type
        uuid ReferenceId
        string ReferenceType
        bool IsRead
        datetime CreatedAt
        datetime ReadAt
    }
```

---

## 4. Database Entities and Relationships

### Entity Details

#### AspNetUsers (Identity)
Managed by ASP.NET Core Identity configured with `IdentityUser<Guid>` and `IdentityRole<Guid>`. The `ApplicationDbContext` extends `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>` so all Identity tables use `Guid` primary keys, consistent with the UUID columns throughout the schema. `ApplicationUser` extends `IdentityUser<Guid>` with a navigation property to `CustomerProfile`. Three roles: **Customer**, **Admin**, **SupportAgent**.

**Role assignment rules:**
- Public registration (`/api/auth/register`) **always** assigns the **Customer** role on the server. The client cannot request or influence role assignment.
- **Admin** and **SupportAgent** roles are assigned only through `SeedData.cs` at startup or through a future authorized admin endpoint (not part of this assessment).
- No endpoint allows a user to escalate their own role.

#### CustomerProfile
One-to-one with `AspNetUsers`. Stores personal and financial information needed for banking applications. Created during customer onboarding (not at registration — a deliberate two-step flow).

> [!NOTE]
> All customer data used for development and demonstration is **synthetic**. No real personal information, real addresses, or real financial data is collected. KYC documents used for testing must be synthetic/sample documents, never real identity documents.

#### Product
Reference table for banking products (e.g., Savings Account, Personal Loan, Credit Card). Seeded at startup. Customers browse active products and apply. Admin CRUD for products is deferred — it is not an assessment requirement.

#### Application
Central banking entity. Each application links one customer to one product. Follows a strict status lifecycle:

```mermaid
stateDiagram-v2
    [*] --> Draft
    Draft --> Submitted : Customer submits
    Submitted --> UnderReview : Admin picks up
    UnderReview --> DocumentsRequested : Admin requests more docs
    DocumentsRequested --> UnderReview : Admin resumes review
    UnderReview --> Approved : Admin approves
    UnderReview --> Rejected : Admin rejects
    Approved --> [*]
    Rejected --> [*]
```

**Application Status Transition Rules:**

| From Status | To Status | Authorized Role | Conditions | Audit |
|---|---|---|---|---|
| Draft | Submitted | Customer | Customer owns the application, required fields are present, and the application-specific email OTP is valid | Record: Draft → Submitted, actor = customer, timestamp |
| Submitted | UnderReview | Admin | — | Record: Submitted → UnderReview, actor = admin, timestamp |
| UnderReview | DocumentsRequested | Admin | Remarks are required (must explain what documents are needed) | Record: UnderReview → DocumentsRequested, actor = admin, timestamp, remarks |
| DocumentsRequested | UnderReview | Admin | Admin resumes review after handling the request | Record: DocumentsRequested → UnderReview, actor = admin, timestamp |
| UnderReview | Approved | Admin | — | Record: UnderReview → Approved, actor = admin, timestamp, optional remarks |
| UnderReview | Rejected | Admin | Remarks are required (must explain the rejection reason) | Record: UnderReview → Rejected, actor = admin, timestamp, remarks |

**Transition enforcement:**
- Any transition not listed above is **rejected** by the service layer (e.g., Draft → Approved, Submitted → Rejected, Approved → anything).
- The `ApplicationService` validates the current status and the caller's role before applying any transition.
- Every successful transition creates an `ApplicationStatusHistory` record with: previous status, new status, `ChangedByUserId` (Guid), `ChangedAt` (UTC), and `Remarks`.
- Customers can never approve, reject, or request documents. Admins can never submit on behalf of a customer.

#### ApplicationStatusHistory
Immutable audit trail. Every status transition creates a new row. Fields: `FromStatus`, `ToStatus`, `ChangedByUserId` (Guid FK to `AspNetUsers`), `Remarks`, `ChangedAt`. Rows are never updated or deleted.

#### Document
KYC documents (ID proof, address proof, income proof, etc.). The actual file is stored through `IFileStorageService` — either on the local filesystem or in a private S3 bucket. The database row stores the storage key and metadata. `VerificationStatus`: Pending → Verified / Rejected.

**Upload flow:**
1. Customer sends the file to the API via multipart POST.
2. API validates: file type (PDF, JPG, PNG only), file size (≤ 10 MB), customer owns the application.
3. API calls `IFileStorageService.UploadAsync()` which stores the file with key `{customerId}/{applicationId}/{documentId}_{filename}`.
4. For `LocalFileStorageService`: file is saved to a configured private directory outside the web root, never publicly accessible.
5. For `S3FileStorageService`: file is streamed to a **private** S3 bucket (no public access policy).
6. The storage key and metadata are persisted to the `Document` table.

**Download flow:**
1. Customer or admin requests a document download.
2. API verifies ownership: customer can only download their own documents; admin can download any.
3. API calls `IFileStorageService.GetDownloadUrlAsync()`.
4. For `LocalFileStorageService`: returns a time-limited signed token URL served by a dedicated API endpoint that re-checks ownership and streams the file.
5. For `S3FileStorageService`: generates a **short-lived pre-signed S3 URL** (5-minute expiry) and returns it to the client.
6. KYC document URLs are **never public**. Every download path enforces authentication and ownership.

#### SupportTicket
Created by customers. Tracks subject, category, priority, status, and AI-detected sentiment. Tickets can close directly from Open or after moving to InProgress. Closed tickets are read-only.

#### TicketMessage
Individual messages within a ticket conversation. `IsAIDraft = true` marks messages generated by the AI assistant that an agent must review before sending.

#### AISummary
AI-generated analysis for a support ticket. All four assessment-required capabilities are stored here:

1. **Ticket summary** — concise summary of the full message thread.
2. **Sentiment analysis** — `SentimentLabel` (Positive, Neutral, Negative, Frustrated) + `SentimentExplanation` (human-readable reasoning).
3. **Suggested response** — a draft reply for the agent to review and edit before sending.
4. **Next-best-action recommendations** — stored as structured `NextBestAction` child rows, each with action, reason, priority, and sort order.

All AI outputs are **drafts for human review**. The AI never:
- Approves or rejects applications.
- Sends responses to customers autonomously.
- Performs any banking action.
- Makes binding decisions.

**AI data protection:** Before calling the Gemini API, the service constructs prompts using only ticket subject, category, and message content. No real customer PII, banking credentials, account numbers, or KYC document content is included in AI prompts. All demo data is synthetic.

**Graceful degradation:** If the Gemini API is unavailable (quota exhausted, network failure, timeout, malformed response), the AI endpoints return a structured error response indicating the failure reason. The frontend displays an appropriate message (e.g., "AI assistant is temporarily unavailable"). Manual ticket handling continues to work without interruption. The `IAIService` implementation catches and logs all external failures without throwing unhandled exceptions.

Regenerated on demand by a support agent, not automatically.

#### Notification
In-app notifications for status changes, document requests, ticket updates. Not email — simple database-backed notifications polled by the frontend.

### Relationship Summary

| Relationship | Type | Constraint |
|---|---|---|
| User → CustomerProfile | 1 : 0..1 | Only customers have profiles |
| CustomerProfile → Application | 1 : N | A customer can have multiple applications |
| Product → Application | 1 : N | A product can have many applications |
| Application → ApplicationStatusHistory | 1 : N | Immutable audit log |
| Application → Document | 1 : N | Documents attached to specific applications |
| CustomerProfile → Document | 1 : N | All documents owned by a customer |
| User → SupportTicket | 1 : N | CreatedBy and AssignedTo |
| SupportTicket → TicketMessage | 1 : N | Conversation thread |
| SupportTicket → AISummary | 1 : 0..1 | One AI analysis per ticket |
| AISummary → NextBestAction | 1 : N | Structured action recommendations |
| User → Notification | 1 : N | Notifications received |

---

## 5. Data Protection Rules

> [!WARNING]
> These rules apply to all implementation work. Violations must be treated as bugs.

### Role Assignment
- `/api/auth/register` **always assigns Customer**. The request body has no role field. The server ignores any attempt to specify a role.
- Admin and SupportAgent users are created only via `SeedData.cs` (or a future admin-only endpoint outside this assessment scope).
- No endpoint allows self-escalation or role modification.

### Ownership Enforcement
- **Applications**: Customers can only create, view, update, and submit their own applications. The service layer filters by `CustomerProfileId` derived from the authenticated user's JWT claims. Admin endpoints use separate routes (`/api/admin/applications`).
- **Documents**: Customers can upload documents to their own drafts and download their own documents. Ownership is verified against the authenticated user before every upload, list, and download operation.
- **Support tickets**: Customers can only create, view, and message on their own tickets. Support agents can view and respond to all tickets. Admin can view all tickets.
- **Notifications**: Users can only read and mark-read their own notifications.

### Secrets Management
- Database connection strings, JWT signing keys, Gemini API keys, and AWS credentials are stored in environment variables or .NET user secrets for local development.
- `appsettings.json` contains only non-sensitive defaults and structure.
- No secrets in frontend code. The frontend communicates only with the backend API; it never calls Gemini or S3 directly.
- `.env.example` documents required variables without values.

### Synthetic Data Only
- All customer profiles, applications, and KYC documents used in development, testing, and demonstration are **synthetic**.
- Seed data uses obviously fake names, addresses, and financial figures.
- Test KYC documents are placeholder PDFs/images, not real identity documents.
- AI prompts are constructed from synthetic ticket content only.

---

## 6. API Endpoint List

### Authentication & Identity

| Method | Endpoint | Auth | Roles | Description |
|---|---|---|---|---|
| POST | `/api/auth/register` | No | — | Validate Turnstile, assign Customer role, and start pending email verification. |
| POST | `/api/auth/verify-email` | No | — | Consume the registration OTP and activate the account. |
| POST | `/api/auth/resend-otp` | No | — | Request a replacement registration OTP using the opaque challenge ID. |
| POST | `/api/auth/login` | No | — | Validate Turnstile, verify password and role, then issue JWTs for eligible accounts. Login does not send an OTP. |
| POST | `/api/auth/refresh` | Yes | Any | Refresh expired token |
| GET | `/api/auth/me` | Yes | Any | Get current user info and role |

### Customer Profile

| Method | Endpoint | Auth | Roles | Description |
|---|---|---|---|---|
| POST | `/api/profile` | Yes | Customer | Create customer profile (onboarding) |
| GET | `/api/profile` | Yes | Customer | Get own profile |
| PUT | `/api/profile` | Yes | Customer | Update own profile |
| GET | `/api/admin/profiles` | Yes | Admin | List all customer profiles (paginated) |
| GET | `/api/admin/profiles/{id}` | Yes | Admin | View specific customer profile |

### Products

Products are seeded at startup and browsed by customers. Admin CRUD for products is deferred — it is not an assessment requirement.

| Method | Endpoint | Auth | Roles | Description |
|---|---|---|---|---|
| GET | `/api/products` | Yes | Any | List active banking products |
| GET | `/api/products/{id}` | Yes | Any | Get product details |

### Applications

| Method | Endpoint | Auth | Roles | Description |
|---|---|---|---|---|
| POST | `/api/applications` | Yes | Customer | Create new application (Draft) |
| GET | `/api/applications` | Yes | Customer | List own applications |
| GET | `/api/applications/{id}` | Yes | Customer | Get own application details (ownership enforced) |
| PUT | `/api/applications/{id}` | Yes | Customer | Update draft application (ownership enforced, Draft status only) |
| POST | `/api/applications/{id}/submission-otp` | Yes | Customer | Send an application-specific OTP to the owner of a draft. |
| POST | `/api/applications/{id}/submit` | Yes | Customer | Atomically consume the application's OTP and transition Draft → Submitted. |
| POST | `/api/applications/{id}/resubmit` | Yes | Customer | Legacy route. Customer-owned submitted applications return HTTP 400 and remain read-only |
| GET | `/api/applications/{id}/history` | Yes | Customer (own), Admin | Get status change history |
| GET | `/api/admin/applications` | Yes | Admin | List all applications (filtered by status, paginated) |
| GET | `/api/admin/applications/{id}` | Yes | Admin | View any application with customer profile and documents |
| POST | `/api/admin/applications/{id}/review` | Yes | Admin | Transition status: Submitted → UnderReview, UnderReview → Approved / Rejected / DocumentsRequested |

### Documents (KYC)

| Method | Endpoint | Auth | Roles | Description |
|---|---|---|---|---|
| POST | `/api/applications/{appId}/documents` | Yes | Customer | Upload KYC document (ownership enforced, type/size validated) |
| GET | `/api/applications/{appId}/documents` | Yes | Customer (own), Admin | List documents for application |
| GET | `/api/documents/{id}/download` | Yes | Customer (own), Admin | Get download URL (ownership verified, then short-lived URL issued) |
| POST | `/api/admin/documents/{id}/verify` | Yes | Admin | Verify or reject a document |

### Support Tickets

Support agents and admins can move an Open ticket to InProgress or Closed. An InProgress ticket can only move to Closed. Closed tickets are read-only.

| Method | Endpoint | Auth | Roles | Description |
|---|---|---|---|---|
| POST | `/api/tickets` | Yes | Customer | Create a support ticket |
| GET | `/api/tickets` | Yes | Customer, SupportAgent | List tickets (own for customer, all for agent) |
| GET | `/api/tickets/{id}` | Yes | Customer (own), SupportAgent, Admin | Get ticket with messages |
| PUT | `/api/tickets/{id}/status` | Yes | SupportAgent, Admin | Move an Open ticket to InProgress or close any active ticket |
| POST | `/api/tickets/{id}/messages` | Yes | Customer (own), SupportAgent | Add message to ticket |

### AI Support Assistant

All responses are drafts/recommendations for the support agent. The AI never takes autonomous action. The ticket analysis endpoint returns a labeled fallback if Gemini is unavailable. Manual ticket handling remains available.

| Method | Endpoint | Auth | Roles | Description |
|---|---|---|---|---|
| POST | `/api/ai/tickets/{id}/summarize` | Yes | SupportAgent | Generate/regenerate ticket summary |
| POST | `/api/ai/tickets/{id}/suggest-response` | Yes | SupportAgent | Generate a draft response |
| POST | `/api/ai/tickets/{id}/analyze-sentiment` | Yes | SupportAgent | Analyze ticket sentiment with explanation |
| POST | `/api/ai/tickets/{id}/next-actions` | Yes | SupportAgent | Recommend next-best actions (structured) |

### Notifications

| Method | Endpoint | Auth | Roles | Description |
|---|---|---|---|---|
| GET | `/api/notifications` | Yes | Any | Get own notifications (paginated) |
| GET | `/api/notifications/unread-count` | Yes | Any | Get unread notification count |
| PUT | `/api/notifications/{id}/read` | Yes | Any | Mark notification as read |
| PUT | `/api/notifications/read-all` | Yes | Any | Mark all as read |

### Health

| Method | Endpoint | Auth | Roles | Description |
|---|---|---|---|---|
| GET | `/health` | No | — | Health check (database connectivity, service status) |

---

## 7. Backend Folder Structure

```
WealthFlow/
├── src/
│   └── WealthFlow.Api/
│       ├── WealthFlow.Api.csproj
│       ├── Program.cs
│       ├── appsettings.json
│       ├── appsettings.Development.json      # .gitignore'd — local secrets
│       │
│       ├── Configuration/                     # Service registration and pipeline setup
│       │   ├── AuthConfiguration.cs
│       │   ├── CorsConfiguration.cs
│       │   ├── DatabaseConfiguration.cs
│       │   ├── OpenApiConfiguration.cs
│       │   └── StorageConfiguration.cs        # Registers IFileStorageService (Local or S3)
│       │
│       ├── Middleware/
│       │   └── ExceptionHandlingMiddleware.cs
│       │
│       ├── Modules/
│       │   ├── Identity/
│       │   │   ├── Controllers/
│       │   │   │   └── AuthController.cs
│       │   │   ├── DTOs/
│       │   │   │   ├── RegisterRequest.cs
│       │   │   │   ├── LoginRequest.cs
│       │   │   │   └── AuthResponse.cs
│       │   │   ├── Services/
│       │   │   │   ├── IAuthService.cs
│       │   │   │   └── AuthService.cs
│       │   │   └── Validators/
│       │   │       ├── RegisterRequestValidator.cs
│       │   │       └── LoginRequestValidator.cs
│       │   │
│       │   ├── Banking/
│       │   │   ├── Controllers/
│       │   │   │   ├── ProfileController.cs
│       │   │   │   ├── ProductController.cs
│       │   │   │   ├── ApplicationController.cs
│       │   │   │   └── AdminController.cs
│       │   │   ├── DTOs/
│       │   │   │   ├── ProfileDto.cs
│       │   │   │   ├── ProductDto.cs
│       │   │   │   ├── ApplicationDto.cs
│       │   │   │   ├── CreateApplicationRequest.cs
│       │   │   │   ├── ReviewApplicationRequest.cs
│       │   │   │   └── ApplicationStatusHistoryDto.cs
│       │   │   ├── Services/
│       │   │   │   ├── IProfileService.cs
│       │   │   │   ├── ProfileService.cs
│       │   │   │   ├── IProductService.cs
│       │   │   │   ├── ProductService.cs
│       │   │   │   ├── IApplicationService.cs
│       │   │   │   ├── ApplicationService.cs
│       │   │   │   ├── INotificationService.cs
│       │   │   │   └── NotificationService.cs
│       │   │   ├── Validators/
│       │   │   │   ├── CreateApplicationRequestValidator.cs
│       │   │   │   └── ProfileDtoValidator.cs
│       │   │   └── Enums/
│       │   │       ├── ApplicationStatus.cs
│       │   │       ├── DocumentType.cs
│       │   │       └── DocumentVerificationStatus.cs
│       │   │
│       │   ├── Documents/
│       │   │   ├── Controllers/
│       │   │   │   └── DocumentController.cs
│       │   │   ├── DTOs/
│       │   │   │   ├── DocumentDto.cs
│       │   │   │   └── VerifyDocumentRequest.cs
│       │   │   ├── Services/
│       │   │   │   ├── IDocumentService.cs
│       │   │   │   ├── DocumentService.cs
│       │   │   │   ├── IFileStorageService.cs
│       │   │   │   ├── LocalFileStorageService.cs
│       │   │   │   └── S3FileStorageService.cs
│       │   │   └── Validators/
│       │   │       └── UploadDocumentRequestValidator.cs
│       │   │
│       │   └── AISupport/
│       │       ├── Controllers/
│       │       │   ├── TicketController.cs
│       │       │   └── AIAssistantController.cs
│       │       ├── DTOs/
│       │       │   ├── TicketDto.cs
│       │       │   ├── TicketMessageDto.cs
│       │       │   ├── CreateTicketRequest.cs
│       │       │   ├── AISummaryDto.cs
│       │       │   └── SentimentAnalysisDto.cs
│       │       ├── Services/
│       │       │   ├── ITicketService.cs
│       │       │   ├── TicketService.cs
│       │       │   ├── IAIService.cs
│       │       │   └── GeminiAIService.cs
│       │       └── Validators/
│       │           └── CreateTicketRequestValidator.cs
│       │
│       ├── Data/
│       │   ├── ApplicationDbContext.cs
│       │   ├── Entities/
│       │   │   ├── ApplicationUser.cs          # Extends IdentityUser<Guid>
│       │   │   ├── CustomerProfile.cs
│       │   │   ├── Product.cs
│       │   │   ├── Application.cs
│       │   │   ├── ApplicationStatusHistory.cs
│       │   │   ├── Document.cs
│       │   │   ├── SupportTicket.cs
│       │   │   ├── TicketMessage.cs
│       │   │   ├── AISummary.cs
│       │   │   ├── NextBestAction.cs
│       │   │   └── Notification.cs
│       │   ├── Configurations/                 # EF Core fluent API
│       │   │   ├── CustomerProfileConfiguration.cs
│       │   │   ├── ApplicationConfiguration.cs
│       │   │   ├── DocumentConfiguration.cs
│       │   │   ├── SupportTicketConfiguration.cs
│       │   │   └── NotificationConfiguration.cs
│       │   ├── Migrations/
│       │   └── SeedData.cs                     # Admin user, SupportAgent user, roles, sample products
│       │
│       └── Common/
│           ├── Constants/
│           │   └── Roles.cs
│           ├── Exceptions/
│           │   ├── NotFoundException.cs
│           │   ├── ForbiddenException.cs
│           │   └── ValidationException.cs
│           └── Models/
│               ├── ApiResponse.cs
│               └── PagedResult.cs
│
└── tests/
    └── WealthFlow.Tests/
        ├── WealthFlow.Tests.csproj
        ├── Unit/
        │   ├── Services/
        │   │   ├── ApplicationServiceTests.cs
        │   │   ├── AuthServiceTests.cs
        │   │   ├── DocumentServiceTests.cs
        │   │   ├── TicketServiceTests.cs
        │   │   └── NotificationServiceTests.cs
        │   └── Validators/
        │       ├── ApplicationRequestValidatorTests.cs
        │       └── DocumentUploadValidatorTests.cs
        └── Integration/
            ├── AuthEndpointTests.cs
            ├── ApplicationWorkflowTests.cs
            ├── DocumentSecurityTests.cs
            ├── DataIsolationTests.cs
            ├── RoleEnforcementTests.cs
            └── AIServiceFailureTests.cs
```

### Design Notes

- **Modules/** keeps each domain area self-contained with its own controllers, DTOs, services, and validators. No cross-module direct dependencies — modules communicate through shared `Data/Entities`.
- **Data/** is the shared persistence layer. All modules use the same `ApplicationDbContext` but each module's service only queries its relevant entities.
- **Common/** holds cross-cutting types (response wrappers, custom exceptions, role constants).
- **Configuration/** keeps `Program.cs` clean by extracting service registration into extension methods. `StorageConfiguration.cs` reads a config flag to register either `LocalFileStorageService` or `S3FileStorageService` as `IFileStorageService`.
- Validators use FluentValidation for declarative, testable request validation.
- **Document.StorageKey** replaces the former `S3Key` — it is storage-backend-agnostic.

---

## 8. Frontend Folder Structure

```
wealthflow-client/
├── package.json
├── vite.config.js
├── tailwind.config.js
├── postcss.config.js
├── index.html
├── .env.example
│
├── public/
│   └── favicon.ico
│
└── src/
    ├── main.jsx
    ├── App.jsx
    │
    ├── api/
    │   ├── axiosInstance.js            # Base config, JWT interceptor, refresh logic
    │   ├── authApi.js
    │   ├── profileApi.js
    │   ├── productApi.js
    │   ├── applicationApi.js
    │   ├── documentApi.js
    │   ├── ticketApi.js
    │   ├── aiApi.js
    │   └── notificationApi.js
    │
    ├── contexts/
    │   ├── AuthContext.jsx
    │   └── NotificationContext.jsx
    │
    ├── hooks/
    │   ├── useAuth.js
    │   ├── useApi.js                   # Generic fetch/loading/error hook
    │   └── useNotifications.js
    │
    ├── components/
    │   ├── layout/
    │   │   ├── AppLayout.jsx           # Sidebar + header + content area
    │   │   ├── Sidebar.jsx
    │   │   ├── Header.jsx
    │   │   └── ProtectedRoute.jsx
    │   ├── common/
    │   │   ├── Button.jsx
    │   │   ├── Input.jsx
    │   │   ├── Select.jsx
    │   │   ├── Table.jsx
    │   │   ├── Pagination.jsx
    │   │   ├── Badge.jsx
    │   │   ├── Modal.jsx
    │   │   ├── EmptyState.jsx
    │   │   ├── LoadingSpinner.jsx
    │   │   ├── ErrorMessage.jsx
    │   │   └── StatusBadge.jsx
    │   └── domain/
    │       ├── ApplicationCard.jsx
    │       ├── ApplicationStatusTimeline.jsx
    │       ├── DocumentUpload.jsx
    │       ├── TicketThread.jsx
    │       ├── AISummaryPanel.jsx
    │       └── NotificationDropdown.jsx
    │
    ├── pages/
    │   ├── auth/
    │   │   ├── LoginPage.jsx
    │   │   └── RegisterPage.jsx
    │   ├── customer/
    │   │   ├── DashboardPage.jsx
    │   │   ├── ProfilePage.jsx
    │   │   ├── ProductsPage.jsx
    │   │   ├── NewApplicationPage.jsx
    │   │   ├── ApplicationDetailPage.jsx
    │   │   ├── MyApplicationsPage.jsx
    │   │   └── MyTicketsPage.jsx
    │   ├── admin/
    │   │   ├── AdminDashboardPage.jsx
    │   │   ├── ApplicationReviewPage.jsx
    │   │   ├── ApplicationsListPage.jsx
    │   │   └── CustomersListPage.jsx
    │   └── support/
    │       ├── TicketQueuePage.jsx
    │       ├── TicketDetailPage.jsx
    │       └── AIAssistantPanel.jsx
    │
    ├── routes/
    │   └── AppRoutes.jsx
    │
    └── utils/
        ├── constants.js
        ├── formatters.js               # Date, currency, status display
        └── validators.js               # Client-side form validation
```

### Design Notes

- **api/** — One file per backend module. `axiosInstance.js` attaches the JWT and handles 401 → token refresh automatically.
- **contexts/** — Only two contexts: auth state and notification polling. No global state library to keep things simple.
- **components/common/** — Reusable UI primitives built with Tailwind. Consistent styling across the application.
- **components/domain/** — Domain-specific composites (e.g., the status timeline, document upload widget, AI panel).
- **pages/** — Organized by role. Route guards ensure customers can't access admin pages and vice versa.
- No state management library (Redux, Zustand). React Context + local state is sufficient for this scope.
- Frontend never communicates directly with Gemini API or file storage — all access goes through the backend API.

---

## 9. Test Plan

### Unit Tests

| Test File | Scenarios |
|---|---|
| `ApplicationServiceTests.cs` | Valid status transitions succeed (Draft→Submitted, Submitted→UnderReview, UnderReview→Approved, UnderReview→Rejected, UnderReview→DocumentsRequested, DocumentsRequested→UnderReview) |
| | **Invalid transitions are rejected** (Draft→Approved, Submitted→Rejected, Approved→UnderReview, Rejected→anything, DocumentsRequested→Approved) |
| | Customer cannot approve or reject applications (role check in service) |
| | Reference number generation produces unique sequential values |
| | Remarks are required for rejection and document request transitions |
| | DocumentsRequested→UnderReview requires an admin. Customer edits and uploads after submission are rejected. |
| `AuthServiceTests.cs` | Registration always assigns Customer role regardless of input |
| | Duplicate email registration fails with appropriate error |
| | JWT token contains correct claims (userId, role) |
| | Login with invalid credentials returns structured error |
| `DocumentServiceTests.cs` | Invalid file types (e.g., `.exe`, `.sh`) are rejected |
| | Oversized files (> 10 MB) are rejected |
| | Customer A cannot upload documents to Customer B's application |
| | Customer A cannot download Customer B's documents |
| | Admin can download any document |
| `ApplicationWorkflowTests.cs` | Ticket creation, message threading, direct closure and closure after InProgress |
| | Customer can only view own tickets |
| | SupportAgent can view all tickets |
| | SupportAgent cannot approve or reject banking applications |
| `NotificationServiceTests.cs` | Notification created when application moves to Approved |
| | Notification created when application moves to Rejected |
| | Notification created when application moves to DocumentsRequested |
| | Notification created when document is verified or rejected |
| `DocumentUploadValidatorTests.cs` | File type validation (PDF, JPG, PNG allowed; others rejected) |
| | File size validation (≤ 10 MB) |
| | Required fields validation |

### Integration Tests

| Test File | Scenarios |
|---|---|
| `AuthEndpointTests.cs` | Register → login → access protected endpoint → token refresh |
| | Registration returns Customer role (never Admin or SupportAgent) |
| `ApplicationWorkflowTests.cs` | Full lifecycle: create Draft → submit → admin picks up (UnderReview) → admin requests docs (DocumentsRequested) → admin handles the request and resumes review (UnderReview) → admin approves |
| | Full lifecycle with rejection: create → submit → review → reject with remarks |
| | Verify complete `ApplicationStatusHistory` chain at each step |
| | Invalid transitions return 400 with descriptive error |
| `DocumentSecurityTests.cs` | Customer uploads valid document → succeeds |
| | Customer uploads invalid file type → 400 |
| | Customer uploads oversized file → 400 |
| | Customer A uploads to Customer B's application → 403 |
| | Customer A requests download of Customer B's document → 403 |
| | Admin requests download of any document → succeeds with valid URL |
| `DataIsolationTests.cs` | Customer A cannot list Customer B's applications |
| | Customer A cannot view Customer B's application detail |
| | Customer A cannot list Customer B's tickets |
| | Customer A cannot view Customer B's ticket detail |
| | Customer A cannot list Customer B's documents |
| `RoleEnforcementTests.cs` | Customer cannot access `/api/admin/*` endpoints → 403 |
| | Customer cannot call review endpoint → 403 |
| | SupportAgent cannot call application review endpoint → 403 |
| | SupportAgent cannot call document verify endpoint → 403 |
| | Unauthenticated requests to protected endpoints → 401 |
| `AIServiceFailureTests.cs` | AI summarize succeeds with valid Gemini response |
| | AI endpoints return structured error when Gemini API times out |
| | AI endpoints return structured error when Gemini returns malformed JSON |
| | AI endpoints return structured error when Gemini quota is exhausted (429) |
| | Manual ticket handling (create, message, status update) works when AI is completely unavailable |

---

## 10. Ten-Day Implementation Plan

> [!IMPORTANT]
> Each day targets a shippable increment. Features are classified as **Mandatory** (core assessment requirements), **Supporting** (needed to demonstrate mandatory features), or **Optional** (can be deferred if time is short). Early deployment uses only verified free-tier services.

### Feature Classification

**Mandatory** (assessment requirements — must be complete):
- Customer registration and profile creation
- Apply for banking products
- Upload KYC documents
- Track application status (full lifecycle with history)
- Receive approval/rejection notifications
- AI ticket summarization
- AI suggested response generation
- AI sentiment analysis
- AI next-best-action recommendations

**Supporting** (needed to make mandatory features work):
- JWT authentication and role-based authorization
- Product catalog (seeded, read-only)
- Admin application review workflow (approve, reject, request documents)
- Document verification by admin
- Support ticket system (create, message, status)
- In-app notification system
- Health-check endpoint

**Optional** (defer if time is short):
- Admin product CRUD
- Advanced ticket lifecycle (WaitingOnCustomer, Closed)
- Formal ticket assignment workflow
- Email notifications
- Admin user management

---

### Day 1 — Project Scaffolding & Authentication

**Backend:**
- Create ASP.NET Core Web API project with folder structure
- Configure PostgreSQL + EF Core with `ApplicationDbContext` extending `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>`
- Implement `ApplicationUser : IdentityUser<Guid>` with Guid-based Identity
- Configure JWT authentication and token generation
- Implement `AuthController` (register — always assigns Customer role, login, refresh, me)
- Seed admin user, support agent user, and roles (Customer, Admin, SupportAgent) via `SeedData.cs`
- Add `ExceptionHandlingMiddleware`
- Add CORS configuration
- Add health-check endpoint (`/health`)
- Configure `.gitignore` to exclude `appsettings.Development.json`
- Create `.env.example` documenting required environment variables

**Frontend:**
- Scaffold React + Vite + Tailwind project
- Configure Tailwind theme (navy/white/teal palette)
- Build `axiosInstance.js` with JWT interceptor
- Build `AuthContext` and `ProtectedRoute`
- Build Login and Register pages
- Set up routing with role-based guards

**Deliverable:** Users can register as customers and log in. JWT auth works end-to-end. Health check responds.

---

### Day 2 — Customer Profile & Product Catalog

**Backend:**
- Implement `CustomerProfile` entity and EF configuration
- Implement `ProfileService` (with ownership enforcement) and `ProfileController`
- Implement `Product` entity, seed sample banking products (Savings Account, Personal Loan, Credit Card, Fixed Deposit)
- Implement read-only `ProductController` (list, detail)
- Add FluentValidation for profile requests

**Frontend:**
- Build `AppLayout` with sidebar navigation and header
- Build profile onboarding form (multi-field, validated)
- Build profile view/edit page
- Build product catalog page (grid of active products)

**Deliverable:** Customers can complete their profile and browse banking products.

---

### Day 3 — Application Submission & Status Tracking

**Backend:**
- Implement `Application`, `ApplicationStatusHistory` entities
- Implement `ApplicationService` with **complete lifecycle enforcement** (Draft → Submitted → UnderReview → DocumentsRequested ↔ UnderReview → Approved / Rejected)
- Implement all transition rules: role authorization, conditions, remarks requirements
- Implement `ApplicationController` (create, update draft, submit, list own, detail, history). Customer writes stop at submission.
- Implement `ReferenceNumber` generation (e.g., `WF-2026-000001`)
- Every transition creates an `ApplicationStatusHistory` record

**Frontend:**
- Build new application form (select product, enter details)
- Build "My Applications" list page with status badges
- Build application detail page with status timeline
- Build draft → submit workflow

**Deliverable:** Customers can apply for banking products and track full application lifecycle.

---

### Day 4 — KYC Documents & Early Deployment

**Backend:**
- Implement `IFileStorageService` interface with `UploadAsync`, `GetDownloadUrlAsync`, `DeleteAsync`
- Implement `LocalFileStorageService` (private directory, signed-token download endpoint)
- Implement `S3FileStorageService` (private bucket, pre-signed URLs — activated via config when AWS access is confirmed)
- Implement `StorageConfiguration.cs` to register the correct implementation based on config
- Implement `Document` entity and `DocumentService` with ownership checks
- Implement `DocumentController` (upload with type/size validation, list, download with ownership verification)
- Implement document verification endpoint for admin

**Frontend:**
- Build document upload component (file picker with client-side type/size validation)
- Integrate upload into application detail page
- Show document list with verification status (Pending, Verified, Rejected)
- Implement download via URL returned by API

**Deployment (free tier only):**
- Set up PostgreSQL on Neon free tier (or Supabase free tier)
- Deploy backend to Render free tier (or equivalent)
- Deploy frontend to Vercel free tier (or Netlify free tier)
- Verify health-check endpoint responds on deployed URL
- Verify register → login → profile → browse products → submit application → upload document flow in deployed environment
- Document deployed URLs in README

**Deliverable:** KYC document upload works with `LocalFileStorageService`. Application is deployed on free-tier infrastructure and verified end-to-end.

---

### Day 5 — Admin Application Review

**Backend:**
- Implement admin endpoints: list all applications (filtered by status, paginated), view any application with customer profile and documents
- Implement review endpoint: Submitted → UnderReview, UnderReview → Approved / Rejected / DocumentsRequested
- Enforce complete transition rules (from Section 4 transition table)
- Record all transitions in `ApplicationStatusHistory` with admin user ID and remarks

**Frontend:**
- Build admin dashboard with application queue (filterable by status)
- Build application review page (application details, customer profile, uploaded documents)
- Build review action panel (approve, reject, request documents — reject and request-docs require remarks)
- Build admin customers list page

**Deliverable:** Admins can review applications through the full lifecycle with an audit trail.

---

### Day 6 — Notifications & First Unit Tests

**Backend:**
- Implement `Notification` entity and `NotificationService`
- Trigger notifications on: application approved, application rejected, documents requested, document verified, document rejected
- Implement notification endpoints (list paginated, unread count, mark read, mark all read)

**Frontend:**
- Build notification dropdown in header (bell icon, unread count badge, notification list)
- Clicking a notification navigates to the relevant application

**Unit tests (Day 6):**
- `ApplicationServiceTests`: all valid transitions succeed; all invalid transitions throw; customer cannot approve/reject; remarks required for rejection and document-request; DocumentsRequested→UnderReview requires an admin
- `NotificationServiceTests`: correct notifications created on approval, rejection, document request, document verification
- `AuthServiceTests`: registration always assigns Customer role

**Deliverable:** Notifications work. First batch of unit tests passes.

---

### Day 7 — Support Ticket System

**Backend:**
- Implement `SupportTicket`, `TicketMessage` entities
- Implement `TicketService` and `TicketController`
- Allow Open → Closed and Open → InProgress → Closed
- Implement message threading (customer and agent can add messages)
- Enforce data isolation: customers see only their own tickets

**Frontend:**
- Build customer "Create Ticket" form
- Build customer ticket list and detail pages with message thread
- Build support agent ticket queue (all tickets, filterable by status)
- Build agent ticket detail page with message thread and status controls

**Unit tests (Day 7):**
- `TicketServiceTests`: creation, message threading, status transitions, customer isolation, SupportAgent cannot perform admin review actions

**Deliverable:** Support ticket system works. Ticket tests pass.

---

### Day 8 — AI Support Assistant

**Backend:**
- Implement Gemini API client (`GeminiAIService` behind `IAIService` interface)
- Configure Gemini API key from environment variables (never in source)
- Implement all four required AI capabilities:
  1. **Ticket summarization** — condenses full ticket message thread into a concise summary
  2. **Suggested response generation** — generates a draft reply; agent must review and explicitly send
  3. **Sentiment analysis** — returns a sentiment label (Positive, Neutral, Negative, Frustrated) with a human-readable explanation
  4. **Next-best-action recommendations** — returns structured `NextBestAction` objects (action, reason, priority)
- Store all AI outputs in `AISummary` and `NextBestAction` entities
- **Data protection**: construct prompts from ticket subject, category, and messages only — no real customer PII, banking credentials, or KYC document content
- **Graceful degradation**: catch Gemini timeouts, network failures, 429 quota errors, malformed responses; return structured error to frontend; log failures; never throw unhandled exceptions
- All AI responses are drafts — the AI never takes autonomous action

**Frontend:**
- Build AI assistant panel on ticket detail page (visible only to support agents)
- Build action buttons: "Summarize", "Suggest Response", "Analyze Sentiment", "Recommend Actions"
- Display AI outputs clearly labeled as AI-generated drafts
- "Suggest Response" populates the message input for agent editing — agent must explicitly send
- Display next-best actions as a structured list (action, reason, priority)
- Show "AI unavailable" message when the backend returns an AI error — ticket handling continues normally

**Deliverable:** Support agents have an AI assistant with all four required capabilities. Graceful degradation when AI is unavailable.

---

### Day 9 — Testing, Security Review & Polish

**Remaining unit tests:**
- `DocumentServiceTests`: invalid file types rejected, oversized files rejected, ownership enforcement
- `DocumentUploadValidatorTests`: file type and size validation

**Integration tests (using WebApplicationFactory + test PostgreSQL):**
- `AuthEndpointTests`: register → login → protected endpoint → refresh; registration always returns Customer role
- `ApplicationWorkflowTests`: full lifecycle including DocumentsRequested loop; rejection with remarks; complete history chain; invalid transitions return 400
- `DocumentSecurityTests`: valid upload succeeds; invalid type → 400; oversized → 400; cross-customer upload → 403; cross-customer download → 403; admin download → succeeds
- `DataIsolationTests`: Customer A cannot list/view Customer B's applications, tickets, or documents
- `RoleEnforcementTests`: Customer → admin endpoints → 403; SupportAgent → review endpoint → 403; SupportAgent → verify document → 403; unauthenticated → 401
- `AIServiceFailureTests`: AI succeeds with valid response; timeout → structured error; malformed response → structured error; 429 → structured error; manual ticket handling works when AI is down

**Security review:**
- Verify all endpoints enforce correct role authorization
- Verify JWT expiry and refresh token flow
- Verify file storage URLs are not publicly accessible
- Verify no secrets in source control or frontend code
- Verify no sensitive data in API error responses

**Frontend polish:**
- Implement loading spinners on all async operations
- Implement empty states (no applications yet, no tickets yet, no notifications)
- Implement error states and form validation feedback
- Responsive layout verification
- Accessibility review (labels, focus states, ARIA attributes)

**Deliverable:** Test suite passes. Security review complete. UI handles all states gracefully.

---

### Day 10 — Final Verification & Documentation

**Final deployment:**
- Deploy all completed features to free-tier hosting
- Run full end-to-end verification in deployed environment
- Verify health-check endpoint
- Verify complete customer journey: register → profile → apply → upload documents → receive approval/rejection notification
- Verify complete admin journey: review application → request documents → verify documents → approve/reject
- Verify complete support journey: customer creates ticket → agent responds → AI assistant generates summary/suggestion/sentiment/actions → agent reviews and sends response
- Verify AI graceful degradation: if Gemini is unavailable, ticket handling works manually

**Documentation:**
- Write README with:
  - Project overview and architecture summary
  - Local development setup instructions (runs fully offline with local PostgreSQL and `LocalFileStorageService`)
  - Environment variables reference (`.env.example`)
  - How to run tests
  - API documentation (Scalar at `/scalar/v1` in Development)
  - Free-tier deployment instructions
  - Deployed URLs (if still active)
- Document key architecture decisions and trade-offs
- Document what was deferred and why (product CRUD, advanced ticket lifecycle, email notifications)
- Document free-tier limitations and potential interruptions

**Deliverable:** Application is deployed, documented, and verified end-to-end. README enables a reviewer to set up, run, and test the project locally without any cloud dependency.

---

## 11. Summary of Tech Decisions

| Concern | Decision |
|---|---|
| Architecture | Modular monolith — single deployable, logically separated modules |
| Auth | ASP.NET Core Identity with `IdentityUser<Guid>` / `IdentityRole<Guid>` + JWT; registration always assigns Customer |
| Database | PostgreSQL — chosen for relational integrity and ACID compliance; Neon or Supabase free tier for deployment |
| Validation | FluentValidation for backend; inline validation for frontend forms |
| File storage | `IFileStorageService` with `LocalFileStorageService` (dev/test) and `S3FileStorageService` (production, if free AWS access confirmed). Private storage, ownership checks, file validation, short-lived download URLs |
| AI integration | Gemini API (free tier via Google AI Studio) behind `IAIService` interface; outputs always marked as drafts; structured `NextBestAction` entities; graceful degradation on failure; no real customer data sent to API |
| Database access | EF Core with explicit fluent configuration; no attribute-based mapping |
| API responses | Consistent `ApiResponse<T>` wrapper with status, message, and data |
| Error handling | Global exception middleware maps custom exceptions to HTTP status codes |
| Frontend state | React Context for auth/notifications; local state elsewhere; frontend never contacts external services directly |
| Styling | Tailwind CSS with navy/white/teal palette defined in config |
| Testing | Unit tests for service logic and validators; integration tests for auth, lifecycle, data isolation, role enforcement, document security, and AI failures |
| Deployment | Free-tier only: Neon/Supabase (DB), Render (API), Vercel (SPA); verified by Day 4; health check at `/health` |
| Cost | Strict zero-cost — all services within free tiers; local fallback for all external dependencies |

---

## Appendix A: Changelog — Corrections Applied to v2

| # | Change | Reason |
|---|---|---|
| 1 | Full application lifecycle preserved and formally documented: Draft → Submitted → UnderReview → DocumentsRequested ↔ UnderReview → Approved / Rejected. Added transition table with authorized roles, conditions, and audit rules | v2 had the state diagram but no formal transition rules, authorization matrix, or conditions for DocumentsRequested → UnderReview |
| 2 | Added `/api/applications/{id}/resubmit` endpoint for the DocumentsRequested → UnderReview transition | Customers need an explicit action to signal they have uploaded the requested documents and are ready for re-review |
| 3 | Added Cost & Dependency Table (Section 2) documenting free-tier limits, account requirements, and fallbacks for every external service | v2 assumed AWS hosting and S3 were free without documenting limits, restrictions, or cost |
| 4 | Deployment targets changed from AWS to verified free-tier services: Neon (PostgreSQL), Render (backend), Vercel (frontend) | Strict zero-cost constraint — AWS free tier requires a credit card and has a 12-month window |
| 5 | `IFileStorageService` abstraction introduced with `LocalFileStorageService` and `S3FileStorageService` implementations | Eliminates hard dependency on AWS S3; local development works without any cloud account; S3 is optional when confirmed free |
| 6 | `Document.S3Key` renamed to `Document.StorageKey` | Storage-backend-agnostic; works with both local and S3 implementations |
| 7 | `AwsConfiguration.cs` replaced with `StorageConfiguration.cs` | Registers `IFileStorageService` implementation based on config flag; no longer AWS-specific |
| 8 | Architecture diagram updated: "AWS S3 Client" → "IFileStorageService", "AWS S3" → "File Storage (Local or S3)", Gemini labeled "(Free Tier)" | Reflects interchangeable storage and zero-cost constraint |
| 9 | Added Data Protection Rules section (Section 5): role assignment, ownership enforcement, secrets management, synthetic data policy | v2 had these rules scattered implicitly; they are now explicit and centralized |
| 10 | Registration endpoint explicitly documented as always-Customer server-side; no role field in request | Prevents role escalation via API manipulation |
| 11 | AI graceful degradation documented: timeout, network failure, quota exhaustion (429), malformed response handling. Manual ticket handling continues when AI is unavailable | v2 did not address AI failure scenarios |
| 12 | AI data protection: prompts constructed from ticket content only, no real PII or KYC data sent to Gemini | Free-tier external API should not receive sensitive information |
| 13 | Test plan expanded (Section 9): added `DocumentServiceTests`, `NotificationServiceTests`, `DocumentUploadValidatorTests`; added `DocumentSecurityTests`, `RoleEnforcementTests`, `AIServiceFailureTests` integration tests; all test scenarios enumerated | v2 test list lacked document validation, notification, role enforcement, and AI failure scenarios |
| 14 | Day 4 now includes deployment (moved from Day 3) to allow document upload to be verified in deployed environment; Day 3 is now fully focused on application lifecycle | Deployment still early (Day 4); Day 3 was overloaded with both application logic and deployment |
| 15 | Ten-day plan adds explicit feature classification: Mandatory, Supporting, Optional | Clarifies what must be completed vs. what can be deferred |
| 16 | LocalFileStorageService download flow documented: time-limited signed-token URL served by a dedicated API endpoint that re-checks ownership | Local file storage needs a secure download mechanism equivalent to S3 pre-signed URLs |
| 17 | Health-check endpoint moved to Day 1 (was Day 3) | Minimal cost; available from first deployment; useful for monitoring |
| 18 | Frontend explicitly documented as never contacting external services (Gemini, S3) directly | Secrets must stay server-side; frontend communicates only with the backend API |

## Appendix B: Changelog — Corrections Applied to v1

| # | Change | Reason |
|---|---|---|
| 1 | PostgreSQL rationale corrected from "Required by assessment" to "Chosen for relational integrity and ACID compliance" | PostgreSQL is our deliberate choice, not an externally imposed requirement |
| 2 | Identity configured as `IdentityUser<Guid>`, `IdentityRole<Guid>`, `IdentityDbContext<..., Guid>` | All database entities use UUID primary keys; Identity must be consistent |
| 3 | `ApplicationStatusHistory.ChangedByUserId` changed from `string` to `uuid` (Guid) FK | Must match the Guid-based Identity user ID |
| 4 | `AISummary.NextBestActions` (string) replaced with a `NextBestAction` child entity (Action, Reason, Priority, SortOrder) | Structured data is queryable, sortable, and renderable as a typed list |
| 5 | `AISummary.SentimentAnalysis` renamed to `SentimentLabel` for clarity | Distinguishes the label from the explanation field |
| 6 | AI-draft semantics reinforced in entity descriptions and Day 8 plan | Assessment requires AI outputs to be drafts for human review |
| 7 | Admin product CRUD deferred; product endpoints reduced to read-only | Not in original assessment requirements |
| 8 | Tickets can close directly from Open or after InProgress | Advanced ticket states are not assessment requirements |
| 9 | S3 upload and download flows documented with explicit security steps | Ownership checks and validation needed to be explicit |
| 10 | Deployment and health-check moved earlier in schedule | Catches environment issues before feature work piles up |
| 11 | Test folder restructured into `Unit/` and `Integration/` | Separation of test types |
| 12 | Unit tests distributed across days instead of all on Day 9 | Avoids late-stage crunch |
| 13–15 | Structural consistency fixes for Guid-based Identity | Type consistency across all entities |


## Rule-based ticket advice

WealthFlow uses synthetic demonstration policies. Recommendations are staff drafts. They do not change tickets, send messages, verify KYC, or decide applications.

### Data and permissions

The existing Admin and SupportAgent ticket permissions gate the assistant. Customers see only their own tickets and never receive the staff analysis. Support staff see derived guidance for the ticket owner. Application review and access to private files retain their existing permissions.

The lookup uses the customer's subject, description and messages, excluding AI drafts. A reference must belong to that customer. An exact catalog name or code can narrow the match. A case question with one matching application can use that record. Conflicting products, multiple references, unknown references and ambiguous matches require clarification. Pure catalog questions can be answered without opening an application. Only the matching application's stage, relevant customer-visible history and document type and verification facts influence the guidance. No file is opened. An earlier unresolved ticket must belong to the same customer and match the subject and category.

### Rules

Each recommendation has a code, reason, priority, source and synthetic policy key. The service returns up to three distinct actions.

| Situation | Action |
| --- | --- |
| Transfer or refund issue | Investigate the transfer through official payments support (`PAYMENT_REVIEW`) or verify the refund and any reversal (`REFUND_REVIEW`). |
| Possible fraud or access problem | Refer suspected misuse for critical security review (`SECURITY_REVIEW`) or guide secure account recovery (`ACCOUNT_HELP`). |
| Application or KYC question | Report the verified stage (`STATUS_<stage>`). Name requested missing files, pending verification or rejected copies. For a filed application, consult the reviewing admin. |
| Product enquiry | Quote the matched catalog terms or ask which product the customer means. |
| Repeated or resolved complaint | Escalate verified unresolved repeat reports, or confirm a reported resolution. |
| Ambiguous case | Request the application reference or one piece of clarifying information. |

Terminal applications suppress document replacement guidance. A verified copy takes precedence over pending and rejected copies of the same type. The database has document types and free-text eligibility requirements, with no mandatory per-product checklist. The assistant cannot infer a missing mandatory file from an empty upload list. It treats named items in the current admin request as leads to confirm. There is no configured review SLA. Submitted applications are read-only and the resubmission service rejects customer resubmission. These constraints rule out invented deadlines, automatic eligibility decisions and customer resubmission advice.

### Gemini, validation and storage

1. `GeminiAIService.GenerateSummaryAsync` sends one JSON-schema request for summary, customer sentiment, its explanation and a complete draft. The interface, API routes and response DTOs stay the same.
2. `TicketConversation` preserves the wording and order of the last 20 non-draft turns and includes the latest customer turn separately. Each field is bounded. Known profile values, identifiers and credential disclosures are withheld. Use synthetic data only. Agent replies provide context for the summary. Only the customer supplies sentiment evidence.
3. The same response can include a validated primary intent, secondary issue, resolution and clarification flags, and a requested duration. The backend checks the duration against the customer’s message. Rules select the actions and priorities. Missing or invalid intent triggers local guidance while valid text outputs remain available.
4. `SavedAnalysis` rechecks the ticket and verified facts while serializing competing saves in PostgreSQL. Viewing an active ticket recomputes actions from the saved intent and current facts. Closed tickets show only saved analysis. A changed policy prompts review of the current demo guidance. New messages mark the analysis outdated. A change in verified facts hides the old draft while retaining saved sentiment.
5. Missing keys, invalid output and provider failures leave AI text unavailable. Staff can still see local NBA guidance. Nothing sends a draft or executes an action automatically.

The catalog and owner-scoped PostgreSQL lookups supply the facts for recommendations. To add a supported scenario, update the approved intent list and its rule in `NextBestActionService`, reference the relevant synthetic policy and test matching and ambiguous cases.

### Reviewer walkthrough

1. Use synthetic accounts. Create drafts for two products and note their references. Open a ticket asking for application status without identifying a product.
2. As support staff, open the ticket. Expect ASK_REFERENCE before any Gemini call. Add the intended reference as the customer and reload the ticket. Expect STATUS_Draft.
3. Upload a synthetic file while the application is editable. Submit with email verification. Start review as admin. Refresh the ticket to see the recorded stage and pending verification. Reject a file as blurry and check the admin referral. Verify it and check that the replacement suggestion disappears.
4. Ask about a named product's eligibility, rate and fees. Compare the reply with the catalog. Ask about suspicious activity to demonstrate critical security review. Never enter real credentials.
5. Generate analysis with a configured Gemini key to inspect the source labels. Refresh the ticket to verify persistence. With no key the staff page still shows local recommendations. Check the customer view for absence of staff suggestions.

Run `dotnet test backend/WealthFlow.slnx -c Release`. The PostgreSQL API test requires `WEALTHFLOW_TEST_POSTGRES` pointing to a fresh disposable loopback database named `wealthflow_nba_test_<lowercase letters or digits>`. The test migrates and populates that database. Never point it at a shared database. Without this setting the integration test is skipped. Gemini is mocked by default. Set `WEALTHFLOW_TEST_GEMINI_KEY` only for an opt-in run of `GeminiUnderstandsSixSyntheticCustomerConversations` against that disposable database. The test runs six combined conversations and standalone refund and fraud enquiries against Gemini and may consume quota. Build the UI with `npm run build` from `frontend`.
