# Nebula Licensing Server 🛡️🔑

<p align="center">
  <img src="https://img.shields.io/badge/.NET-10.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" />
  <img src="https://img.shields.io/badge/C%23-13.0-239120?style=for-the-badge&logo=csharp&logoColor=white" />
  <img src="https://img.shields.io/badge/ASP.NET_Core-Web_API-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" />
  <img src="https://img.shields.io/badge/Security-RSA_2048_Signing-red?style=for-the-badge" />
  <img src="https://img.shields.io/badge/Database-SQL_Server-CC292B?style=for-the-badge&logo=microsoftsqlserver&logoColor=white" />
</p>

---

## 📖 Overview

**Nebula Licensing Server** is a robust, enterprise-ready software licensing, device authorization, and digital rights management (DRM) system built with **ASP.NET Core (.NET 10)**. It enables software vendors to generate, activate, validate, and revoke software licenses securely using asymmetric cryptographic signatures (RSA/ECDSA), hardware fingerprinting, and JWT tokens.

---

## ✨ Key Features

- **🔐 Cryptographic Integrity:** All issued licenses and validation responses are digitally signed using Private/Public Key pairs to prevent spoofing and tampering.
- **💻 Hardware Binding:** Supports binding license keys to client machine fingerprints (CPU ID, Motherboard UUID, MAC addresses) to prevent unauthorized redistribution.
- **🔄 Lifecycle Management:**
  - License Generation (Trial, Standard, Lifetime, Floating).
  - Online & Offline Activation.
  - Heartbeat checks & dynamic license expiration/revocation.
- **📊 Comprehensive Admin Dashboard:** Razor-based administrative panel to view real-time license statistics, active sessions, and client health.
- **📝 Audit & Compliance Logging:** Full audit trail tracking every validation request, administrative action, and activation attempt.
- **🛡️ JWT Authentication & RBAC:** Secure API endpoints protected by JSON Web Tokens with granular permission roles.

---

## 🏗️ Architecture & Tech Stack

```text
NebulaLicensingServer/
├── Controllers/         # REST API & Razor Dashboard Controllers
├── Models/              # Domain entities (License, Admin, AuditLog)
├── DTOs/                # Request & Response Contracts with FluentValidation
├── Services/            # Core business logic (License, Signing, Auth, Audit)
├── Data/                # EF Core DbContext, Configurations, Migrations
├── Security/            # RSA key management, JWT tokens & Policies
└── Views/               # Admin Razor Views & Dashboard
```

- **Framework:** ASP.NET Core (.NET 10)
- **Database:** Microsoft SQL Server with Entity Framework Core
- **Validation:** FluentValidation
- **Authentication:** JWT (JSON Web Tokens) with Refresh Tokens
- **Cryptography:** RSA-SHA256 Asymmetric Signing

---

## 🚀 Getting Started

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [SQL Server (or LocalDB)](https://www.microsoft.com/en-us/sql-server/sql-server-downloads)

### 1. Clone & Configure
```bash
git clone https://github.com/mo7amed789/NebulaLicensingServer.git
cd NebulaLicensingServer
```

### 2. Database Setup & Migration
Update your connection string in `appsettings.json` and apply migrations:
```bash
dotnet ef database update
```

### 3. Run the Server
```bash
dotnet run --project NebulaLicensingServer
```
Navigate to `https://localhost:7000/swagger` to inspect API documentation or `https://localhost:7000/dashboard` for the admin portal.

---

## 📜 License
This project is licensed under the MIT License.
