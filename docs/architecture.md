# Architecture Documentation

## Overview

The system follows **Clean Architecture** principles with a clear separation of concerns across four layers:

```
┌─────────────────────────────────────┐
│              API Layer              │
│  Controllers · Middleware · Hubs    │
├─────────────────────────────────────┤
│         Application Layer           │
│  DTOs · Interfaces · Validators     │
├─────────────────────────────────────┤
│         Domain Layer                │
│  Entities · Enums · Core Logic      │
├─────────────────────────────────────┤
│       Infrastructure Layer          │
│  DbContext · Repositories · Migrations
└─────────────────────────────────────┘
```

## Backend Architecture

### Clean Architecture Layers

| Layer | Responsibility | Key Files |
|-------|---------------|-----------|
| **Domain** | Core business entities and enums | `Domain/Entities/*.cs` |
| **Application** | DTOs, interfaces, validation rules | `Application/DTOs/`, `Application/Interfaces/`, `Application/Validators/` |
| **Infrastructure** | Data access, external services | `Infrastructure/Data/`, `Infrastructure/Repositories/` |
| **API** | HTTP handlers, middleware, real-time hubs | `Api/Controllers/`, `Api/Middleware/`, `Api/Hubs/` |

### Authentication Flow

```
┌──────────┐    POST /login     ┌─────────────┐    Validate     ┌──────────┐
│  Client  │ ─────────────────► │  AuthController │ ───────────► │ AuthService│
└──────────┘                    └─────────────┘                └────┬─────┘
                                                                    │
                              ┌─────────────┐    Generate tokens   │
                              │  JwtService │ ◄────────────────────┘
                              └──────┬──────┘
                                     │
                              ┌──────▼──────┐
                              │   Response   │
                              │ accessToken  │
                              │ refreshToken │
                              └─────────────┘
```

- **Access Token**: JWT, 15-minute expiry, contains claims (userId, role, regionId, ovdId)
- **Refresh Token**: 64 random bytes, Base64, 7-day expiry, stored in DB
- **Rotation**: New refresh token issued on every login/refresh; old token invalidated

### Authorization Model

**Roles** (hierarchical):
1. **SuperAdmin** — Full system access
2. **RegionalAdmin** — Access to assigned region and all its OVDs
3. **OVDAdmin** — Access to assigned OVD only
4. **Auditor** — Read-only access to all data

**Data-Level Filtering**: Controllers use `ICurrentUserService` to filter queries by `RegionId` and `OvdId` claims.

### Security Middleware Pipeline

```
Request → SecurityHeaders → SerilogLogging → RateLimiter → CORS → Auth → Authorization → Controllers/Hubs
```

| Middleware | Purpose |
|-----------|---------|
| `SecurityHeadersMiddleware` | CSP, HSTS, X-Frame-Options, XSS protection |
| `RateLimiter` | Fixed-window limiting: 100/min general, 10/min auth |
| `CORS` | Allows frontend origins with credentials |
| `Authentication` | JWT Bearer validation |
| `Authorization` | Role-based policy enforcement |

### Real-Time Communication

**SignalR Hub**: `NotificationHub` at `/hubs/notifications`

- Requires `[Authorize]` — only authenticated clients
- Token passed via `access_token` query parameter for WebSocket connections
- Clients grouped by role for targeted broadcasts

### Database Schema

```
Users ──┬── RoleId ──► Roles
        ├── RegionId ──► Regions
        └── OvdId ──► Ovds

Workstations ──┬── RegionId ──► Regions
               └── OvdId ──► Ovds

Incidents ──┬── WorkstationId ──► Workstations
            └── DeviceId ──► Devices

Devices ── WorkstationId ──► Workstations

RemoteSessions ── WorkstationId ──► Workstations

AuditLogs ── UserId ──► Users
```

## Frontend Architecture

### Tech Stack

- **React 19** with functional components and hooks
- **TypeScript** for type safety
- **Vite** for fast development builds
- **MUI (Material-UI)** for component library
- **Redux Toolkit** for global state management (auth)
- **Axios** for HTTP client
- **SignalR** for real-time updates

### State Management

| State | Solution |
|-------|----------|
| Authentication | Redux Toolkit (`authSlice`) |
| API Data | React Query / local component state |
| Real-time | SignalR connection context |
| UI State | Local React state |

### Routing

| Route | Page | Access |
|-------|------|--------|
| `/` | Dashboard | Authenticated |
| `/workstations` | Workstation Management | Authenticated |
| `/incidents` | Incident Center | Authenticated |
| `/map` | Belarus Map | Authenticated |
| `/remote-sessions` | Remote Sessions | Authenticated |
| `/audit-logs` | Audit Logs | Authenticated |
| `/login` | Login | Public |

## Agent Architecture

### Components

| Service | Responsibility |
|---------|---------------|
| **RegistrationService** | Registers workstation with backend on startup |
| **HeartbeatService** | Sends periodic heartbeat (30s interval) |
| **UsbMonitorService** | Detects USB insertion/removal via WMI |
| **ProcessMonitorService** | Tracks process starts/stops |
| **NetworkMonitorService** | Collects network adapter snapshots |
| **SignalRClient** | Maintains real-time connection to backend |

### USB Blocking

- Uses Windows Registry (`HKLM\SYSTEM\CurrentControlSet\Services\USBSTOR`)
- Requires Administrator privileges
- Gracefully degrades to logging-only mode when non-elevated

## Infrastructure

### Docker Services

| Service | Image | Port | Purpose |
|---------|-------|------|---------|
| `postgres` | `postgres:16-alpine` | `5432` | Primary database |
| `redis` | `redis:7-alpine` | `6379` | Distributed cache |
| `rabbitmq` | `rabbitmq:3-management-alpine` | `5672`, `15672` | Message broker |
| `backend` | Build from `backend/Dockerfile` | `5000` | API server |
| `frontend` | Build from `frontend/Dockerfile` | `80` | Static files (Nginx) |
| `guacamole` | `guacamole/guacamole:latest` | `8080` | Remote desktop gateway |
| `guacd` | `guacamole/guacd:latest` | `4822` | Guacamole daemon |

### Network

All services communicate via Docker default bridge network (`dp_kimi_default`).

## Deployment Considerations

### Production Checklist

- [ ] Replace default JWT secret with cryptographically secure key
- [ ] Enable HTTPS (`UseHttpsRedirection`) with valid certificate
- [ ] Restrict CORS origins to production domain
- [ ] Configure PostgreSQL with strong passwords and SSL
- [ ] Set up log aggregation (ELK/Loki)
- [ ] Configure health checks and monitoring
- [ ] Enable database backups
- [ ] Review and tighten RateLimiter policies

### Scaling

- **Backend**: Stateless — can scale horizontally behind a load balancer
- **SignalR**: Requires sticky sessions or Redis backplane for multi-instance deployments
- **Database**: Single PostgreSQL instance; consider read replicas for reporting
- **Agent**: One agent per workstation; no scaling concerns
