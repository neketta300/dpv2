# OVD Monitoring System — Development Skill

## Overview

This skill provides guidelines for developing the **Centralized Workstation Monitoring and Peripheral Device Control System for Belarus Internal Affairs Departments (ОВД РБ)**.

## Architecture

- **Backend**: ASP.NET Core 8+ with Clean Architecture (Api / Application / Domain / Infrastructure)
- **Frontend**: React 18+ + TypeScript + Vite + MUI + Redux Toolkit
- **Agent**: .NET 8+ Worker Service (Windows Service compatible)
- **Database**: PostgreSQL + EF Core
- **Cache**: Redis
- **Queue**: RabbitMQ
- **Realtime**: SignalR
- **Remote Access**: Apache Guacamole (Docker)

## Development Rules

### Iterative Development

- Implement ONLY one logical feature group per iteration
- Ensure the project compiles successfully after every change
- Fix all terminal/runtime errors before continuing
- Test manually after each stage

### Backend Rules

- Use Clean Architecture: separate Controllers / Services / Repositories
- Use EF Core migrations for database schema changes
- Use FluentValidation for input validation
- Use JWT authentication middleware
- Use SignalR hubs for realtime events
- Use async/await everywhere
- Add Serilog logging to all services
- Use DTOs for API contracts (never expose entities directly)
- Use repository pattern for data access
- Follow SOLID principles

### Frontend Rules

- Use feature-based folder structure
- Use TypeScript strictly (no `any`)
- Use Redux Toolkit for state management
- Use MUI components consistently
- Avoid prop drilling
- Use reusable components
- Use Axios with interceptors for API calls
- Use React Router for navigation
- Connect to SignalR for realtime updates

### Agent Rules

- Must auto-start as Windows Service
- Must reconnect automatically to backend
- Must work silently in background
- Must buffer events while offline
- Must send buffered events after reconnect
- Use Serilog for logging
- Use WMI + ManagementEventWatcher for USB monitoring
- Use Windows Registry for device blocking
- DO NOT implement kernel drivers

## Coding Standards

### C#

```csharp
// Use explicit types, async/await, dependency injection
public class WorkstationService : IWorkstationService
{
    private readonly IWorkstationRepository _repository;
    private readonly ILogger<WorkstationService> _logger;

    public WorkstationService(
        IWorkstationRepository repository,
        ILogger<WorkstationService> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task<WorkstationDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        _logger.LogInformation("Getting workstation {Id}", id);
        var entity = await _repository.GetByIdAsync(id, ct);
        return entity?.ToDto();
    }
}
```

### TypeScript

```typescript
// Use interfaces, strict typing, Redux Toolkit patterns
interface Workstation {
  id: string;
  hostname: string;
  status: 'online' | 'offline';
}

// Use RTK Query or createAsyncThunk for API calls
```

## Database Entities

All entities must include:
- `id` as UUID primary key
- `created_at` timestamp
- Proper navigation properties for EF Core

Key entities: `Users`, `Roles`, `Regions`, `OVDs`, `Workstations`, `Devices`, `Incidents`, `Processes`, `AuditLogs`, `RemoteSessions`

## API Design

- Base route: `/api/v1`
- Use REST conventions
- Return consistent response wrappers
- Use proper HTTP status codes
- Protect all routes except auth endpoints

## SignalR Events

Backend emits:
- `device_connected`
- `device_blocked`
- `incident_created`
- `workstation_online`
- `workstation_offline`
- `process_started`

## Environment Variables

Backend:
```env
ConnectionStrings__DefaultConnection=Host=localhost;Database=security_monitoring;Username=postgres;Password=postgres
Jwt__Secret=your-super-secret-key-min-32-chars
Jwt__Issuer=OvdMonitoring
Jwt__Audience=OvdMonitoringClient
Redis__ConnectionString=localhost:6379
RabbitMq__Host=localhost
```

## Testing Checklist Per Stage

1. Build succeeds (`dotnet build`, `npm run build`)
2. No terminal errors
3. No console/browser errors
4. Database migrations apply cleanly
5. API endpoints respond correctly
6. SignalR connects without errors
7. Frontend renders without React errors

## Security Requirements

- Passwords hashed with BCrypt
- JWT access + refresh tokens
- HTTPS/TLS for transport
- Role-based access control (RBAC)
- Audit logging for all admin actions
- Rate limiting on auth endpoints

## Deployment

Use Docker Compose for local development:
```yaml
# See docker-compose.yml in project root
```

## Regions of Belarus

System must support:
- Brest Region
- Vitebsk Region
- Gomel Region
- Grodno Region
- Minsk Region
- Mogilev Region
- Minsk City
