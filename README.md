# Centralized Workstation Monitoring System (ОВД РБ)

Enterprise-grade centralized security monitoring system for Windows workstations.

## Components

| Component | Technology | Purpose |
|-----------|-----------|---------|
| **Backend** | ASP.NET Core 10, Clean Architecture | REST API, SignalR, business logic |
| **Frontend** | React 19 + TypeScript + Vite + MUI | Web dashboard |
| **Agent** | .NET 10 Worker Service | Windows endpoint monitoring |
| **Database** | PostgreSQL 16 | Primary data storage |
| **Cache/Queue** | Redis, RabbitMQ | Caching, messaging |
| **Remote Access** | Apache Guacamole | Browser-based RDP/VNC/SSH |

## Architecture Overview

```
┌─────────────┐      ┌─────────────┐      ┌─────────────┐
│   Agent     │◄────►│   Backend   │◄────►│  Frontend   │
│  (Windows)  │      │  (ASP.NET)  │      │   (React)   │
└─────────────┘      └──────┬──────┘      └─────────────┘
                            │
       ┌────────────────────┼────────────────────┐
       ▼                    ▼                    ▼
  ┌─────────┐        ┌──────────┐        ┌──────────┐
  │PostgreSQL│        │  Redis   │        │ RabbitMQ │
  └─────────┘        └──────────┘        └──────────┘
       ▼
  ┌──────────┐
  │Guacamole │
  │(Remote)  │
  └──────────┘
```

- **Clean Architecture**: Domain → Application → Infrastructure → API
- **JWT Authentication** with refresh token rotation
- **RBAC**: SuperAdmin, RegionalAdmin, OVDAdmin, Auditor
- **Real-time**: SignalR hub for live updates
- **Audit Logging**: All admin actions tracked

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Node.js 24+](https://nodejs.org/)
- [Docker Desktop](https://www.docker.com/products/docker-desktop)
- [PostgreSQL 16](https://www.postgresql.org/) (or use Docker)

## Environment Variables

Backend (`backend/src/Api/appsettings.json` or env vars):

| Variable | Description | Default |
|----------|-------------|---------|
| `ConnectionStrings__DefaultConnection` | PostgreSQL connection string | `Host=localhost;Database=security_monitoring;Username=postgres;Password=postgres` |
| `Jwt__Secret` | JWT signing key (min 32 chars) | *(required)* |
| `Jwt__Issuer` | JWT issuer | `OvdMonitoring` |
| `Jwt__Audience` | JWT audience | `OvdMonitoringClient` |
| `Jwt__AccessTokenExpiryMinutes` | Access token lifetime | `15` |
| `Jwt__RefreshTokenExpiryDays` | Refresh token lifetime | `7` |

Frontend (`frontend/.env`):

| Variable | Description | Default |
|----------|-------------|---------|
| `VITE_API_BASE_URL` | Backend API URL | `http://localhost:5050/api/v1` |
| `VITE_SIGNALR_URL` | SignalR hub URL | `http://localhost:5050/hubs/notifications` |

## Docker Setup

Start the full infrastructure stack:

```powershell
# All services (PostgreSQL, Redis, RabbitMQ, Backend, Frontend, Guacamole)
docker compose up -d
```

Services will be available at:
- Frontend: http://localhost
- Backend API: http://localhost:5000/api/v1
- Guacamole: http://localhost:8080/guacamole/
- RabbitMQ Management: http://localhost:15672

To rebuild after code changes:

```powershell
docker compose up -d --build backend
docker compose up -d --build frontend
```

## Manual Launch (Development)

### 1. Start Infrastructure

```powershell
docker compose up -d postgres redis rabbitmq guacd guacamole
```

### 2. Start Backend

```powershell
cd backend/src/Api
dotnet run --urls "http://localhost:5050"
```

Swagger UI: http://localhost:5050/swagger

### 3. Start Frontend

```powershell
cd frontend
npm install
npm run dev
```

Dev server: http://localhost:5173

### 4. Start Agent

```powershell
cd agent
dotnet run
```

> **Note:** The agent requires Windows and Administrator privileges for USB blocking features.

### Agent Configuration

Edit `agent/appsettings.json` to assign region and OVD:

```json
{
  "Backend": {
    "Url": "http://localhost:5000"
  },
  "Agent": {
    "HeartbeatIntervalSeconds": 30,
    "RegionId": "10000000-0000-0000-0000-000000000005",
    "OvdId": ""
  }
}
```

Available region IDs:
- `10000000-0000-0000-0000-000000000001` — Brest Region
- `10000000-0000-0000-0000-000000000002` — Vitebsk Region
- `10000000-0000-0000-0000-000000000003` — Gomel Region
- `10000000-0000-0000-0000-000000000004` — Grodno Region
- `10000000-0000-0000-0000-000000000005` — Minsk Region
- `10000000-0000-0000-0000-000000000006` — Mogilev Region
- `10000000-0000-0000-0000-000000000007` — Minsk City

The agent will send these values during workstation registration.

## Test Accounts

| Username | Password | Role | Scope |
|----------|----------|------|-------|
| `admin` | `admin123` | SuperAdmin | All regions & OVDs |
| `regional` | `regional123` | RegionalAdmin | Brest region |
| `ovd` | `ovd123` | OVDAdmin | Brest region OVD |
| `auditor` | `auditor123` | Auditor | Read-only, all regions |

## API Endpoints

### Authentication
- `POST /api/v1/auth/login` — Login, returns JWT
- `POST /api/v1/auth/refresh` — Refresh access token
- `POST /api/v1/auth/logout` — Logout (invalidates refresh token)

### Core Resources
- `GET /api/v1/dashboard/stats` — Dashboard statistics
- `GET /api/v1/dashboard/regions` — Region statistics for map
- `GET /api/v1/workstations` — Workstation list
- `POST /api/v1/workstations/register` — Agent registration
- `POST /api/v1/workstations/heartbeat` — Agent heartbeat
- `GET /api/v1/incidents` — Incident list
- `PATCH /api/v1/incidents/{id}/resolve` — Resolve incident
- `GET /api/v1/devices` — Device list
- `POST /api/v1/devices/{id}/approve` — Approve device
- `POST /api/v1/devices/{id}/block` — Block device
- `GET /api/v1/remotesessions` — Remote session list
- `POST /api/v1/remotesessions` — Create remote session
- `GET /api/v1/auditlogs` — Audit log list

### Real-time
- SignalR Hub: `/hubs/notifications`

## Security Features

- JWT Bearer authentication with 15-minute access tokens
- Refresh token rotation (7-day expiry)
- Rate limiting: 100 req/min general, 10 req/min auth endpoints
- Security headers: CSP, HSTS, X-Frame-Options, X-Content-Type-Options
- Role-based access control (RBAC) with data-level filtering
- Audit logging for all administrative actions
- Input validation via DataAnnotations + FluentValidation

## Project Structure

```
/
├── backend/              # ASP.NET Core Web API
│   ├── src/
│   │   ├── Api/          # Controllers, middleware, services
│   │   ├── Application/  # DTOs, interfaces, validators
│   │   ├── Domain/       # Entities, enums
│   │   └── Infrastructure/ # DbContext, repositories, migrations
│   └── Dockerfile
├── frontend/             # React + TypeScript SPA
│   ├── src/
│   │   ├── pages/        # Dashboard, Workstations, Incidents, Map, etc.
│   │   ├── components/   # Reusable UI components
│   │   ├── store/        # Redux Toolkit slices
│   │   └── api/          # Axios instance
│   └── Dockerfile
├── agent/                # .NET Worker Service
│   └── src/
│       └── Agent/        # USB monitoring, process tracking, network monitoring
├── docker-compose.yml    # Full infrastructure stack
├── README.md
├── spec.md               # System specification
├── steps.md              # Development roadmap
└── docs/                 # Architecture documentation
```

## Stopping / Shutdown

### Stop All Docker Services

```powershell
cd C:\DP_KIMI
docker compose down
```

To also remove volumes (database data will be lost):

```powershell
docker compose down -v
```

### Stop Individual Services

```powershell
# Stop only backend and frontend
docker compose stop backend frontend

# Stop infrastructure (postgres, redis, rabbitmq, guacamole)
docker compose stop postgres redis rabbitmq guacamole guacd
```

### Stop Backend (Manual)

Press `Ctrl + C` in the terminal where `dotnet run` is running.

Or find and kill the process:

```powershell
taskkill /F /IM Api.exe
```

### Stop Frontend (Manual)

Press `Ctrl + C` in the terminal where `npm run dev` is running.

### Stop Agent

**Method 1 — Via system tray:**
Right-click the agent icon in the system tray and select **«Выход»**.

**Method 2 — Via admin panel:**
1. Open http://localhost and login as admin
2. Go to **«Рабочие станции»**
3. Click the 🔴 **«Отключить агента»** button on the target workstation

**Method 3 — Kill process:**

```powershell
taskkill /F /IM Agent.exe
```

### Stop Agent Service (if installed as Windows Service)

```powershell
net stop OvdMonitoringAgent
# or
sc stop OvdMonitoringAgent
```

To remove the service completely:

```powershell
sc delete OvdMonitoringAgent
```

## Documentation

- `spec.md` — Full system specification
- `steps.md` — Step-by-step development roadmap
- `docs/architecture.md` — Architecture decisions and diagrams
- `AGENTS.md` — AI development guidelines

## License

Academic project — Belarusian State University of Informatics and Radioelectronics.
"# dp" 
"# dp" 
"# dpv2" 
