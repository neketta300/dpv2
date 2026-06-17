# AI DEVELOPMENT ROADMAP
# Step-by-Step Implementation Plan
# Централизованная система мониторинга рабочих станций ОВД РБ

---

# IMPORTANT DEVELOPMENT RULES

This project MUST be developed iteratively.

AI MUST NOT generate the entire project in one step.

Each stage must:

1. implement only one logical feature group;
2. compile successfully;
3. run successfully;
4. be manually tested;
5. have all terminal errors fixed before continuing.

NEVER move to the next stage if:

- there are compilation errors;
- runtime errors exist;
- database migrations failed;
- API endpoints do not work;
- SignalR connection is broken;
- frontend has rendering errors.

---

# GLOBAL DEVELOPMENT FLOW

Development order:

```text
1. Backend foundation
2. Database
3. Authentication
4. Frontend foundation
5. Agent foundation
6. Agent ↔ Backend communication
7. Device monitoring
8. Process monitoring
9. Notifications
10. Dashboard
11. Map
12. Remote access
13. Security hardening
14. Docker deployment
```

---

# STAGE 1 — CREATE PROJECT STRUCTURE

# Goal

Initialize all projects and repositories.

---

# Tasks

Create folders:

```text
/backend
/frontend
/agent
/infrastructure
/docs
```

---

# Backend

Create ASP.NET Core Web API.

Requirements:

- .NET 8
- Clean Architecture structure
- Swagger enabled
- PostgreSQL connection placeholder
- Serilog logging

---

# Frontend

Create React + TypeScript + Vite app.

Requirements:

- React Router
- MUI
- Redux Toolkit
- Axios

---

# Agent

Create .NET Worker Service.

Requirements:

- Windows Service compatible
- Serilog logging
- appsettings.json
- Background loop

---

# Validation Checklist

Before moving forward:

- backend builds successfully;
- frontend starts successfully;
- agent starts successfully;
- no terminal errors;
- Swagger opens;
- React page opens;
- agent logs appear in console.

---

# STAGE 2 — DATABASE INITIALIZATION

# Goal

Connect PostgreSQL and create initial schema.

---

# Tasks

Install PostgreSQL.

Create database:

```text
security_monitoring
```

---

# Backend Tasks

Install EF Core packages.

Create DbContext.

Create entities:

- Users
- Roles
- Regions
- OVDs
- Workstations

Create migrations.

Run migrations.

---

# Validation Checklist

Verify:

- migrations run successfully;
- tables exist;
- backend connects to database;
- no EF Core errors;
- Swagger still works.

---

# STAGE 3 — AUTHENTICATION SYSTEM

# Goal

Implement JWT authentication.

---

# Tasks

Create:

- login endpoint;
- refresh token endpoint;
- logout endpoint;
- password hashing.

Use:

- BCrypt
- JWT

---

# Required Features

- role support;
- access token;
- refresh token;
- auth middleware.

---

# Validation Checklist

Verify:

- login works;
- JWT token returned;
- protected routes blocked without token;
- protected routes accessible with token;
- invalid password rejected.

---

# STAGE 4 — ROLE-BASED ACCESS CONTROL (RBAC)

# Goal

Implement permissions.

---

# Tasks

Roles:

- SuperAdmin
- RegionalAdmin
- OVDAdmin
- Auditor

Add authorization policies.

Restrict routes by role.

---

# Validation Checklist

Verify:

- Auditor cannot edit;
- OVDAdmin only sees own OVD;
- RegionalAdmin only sees own region;
- SuperAdmin sees everything.

---

# STAGE 5 — FRONTEND AUTHENTICATION

# Goal

Connect frontend to backend auth.

---

# Tasks

Create:

- login page;
- protected routes;
- token storage;
- logout flow;
- auth context/store.

---

# Validation Checklist

Verify:

- login works from UI;
- token persists after refresh;
- logout works;
- unauthorized users redirected to login;
- no console errors.

---

# STAGE 6 — WORKSTATION REGISTRATION

# Goal

Allow agents to register themselves.

---

# Backend Tasks

Create endpoints:

```text
POST /api/v1/workstations/register
POST /api/v1/workstations/heartbeat
```

---

# Agent Tasks

On startup:

- generate unique ID;
- send registration request;
- send heartbeat every 30 seconds.

---

# Validation Checklist

Verify:

- workstation appears in DB;
- heartbeat updates last_seen;
- online/offline status works;
- reconnect works after backend restart.

---

# STAGE 7 — SIGNALR REALTIME CONNECTION

# Goal

Implement realtime communication.

---

# Backend Tasks

Create SignalR hub.

---

# Frontend Tasks

Connect SignalR client.

Display realtime test messages.

---

# Agent Tasks

Connect to SignalR.

Support reconnect.

---

# Validation Checklist

Verify:

- frontend receives realtime events;
- agent reconnects automatically;
- backend logs connections;
- no websocket errors.

---

# STAGE 8 — USB MONITORING

# Goal

Detect USB device connections.

---

# Agent Tasks

Implement:

- USB insertion detection;
- USB removal detection;
- device metadata extraction.

Collect:

- device name;
- VID/PID;
- serial number;
- manufacturer.

---

# Backend Tasks

Create:

- Devices table;
- Incidents table.

Create API endpoint for incidents.

---

# Validation Checklist

Test with real USB device.

Verify:

- insertion detected;
- removal detected;
- incident created;
- device stored in DB;
- frontend receives realtime notification.

---

# STAGE 9 — USB BLOCKING

# Goal

Block unauthorized devices.

---

# Tasks

Implement:

- whitelist;
- blacklist;
- automatic blocking.

Use:

- Windows Registry;
- Device Installation Restrictions.

DO NOT implement drivers.

---

# Validation Checklist

Verify:

- unauthorized USB blocked;
- authorized USB allowed;
- notifications appear;
- policy survives reboot.

---

# STAGE 10 — WINDOWS NOTIFICATIONS

# Goal

Notify local users.

---

# Agent Tasks

Implement Windows Toast notifications.

Examples:

```text
Unauthorized USB device detected.
Device blocked by security policy.
```

---

# Validation Checklist

Verify:

- notification appears;
- no duplicate notifications;
- notifications work after reboot.

---

# STAGE 11 — PROCESS MONITORING

# Goal

Track running processes.

---

# Agent Tasks

Detect:

- process start;
- process stop.

Collect:

- PID;
- parent PID;
- path;
- user;
- timestamps.

---

# Backend Tasks

Create Processes table.

Implement retention cleanup:

- delete process history older than 3 days.

---

# Validation Checklist

Verify:

- processes appear in DB;
- timestamps correct;
- cleanup works;
- no memory leaks.

---

# STAGE 12 — NETWORK MONITORING

# Goal

Track network interfaces.

---

# Agent Tasks

Monitor:

- Ethernet;
- Wi-Fi;
- VPN interfaces.

Collect:

- MAC;
- IP;
- adapter name;
- status changes.

---

# Validation Checklist

Verify:

- adapter disconnect detected;
- reconnect detected;
- incidents generated;
- DB updated.

---

# STAGE 13 — DASHBOARD UI

# Goal

Create admin dashboard.

---

# Frontend Tasks

Create:

- sidebar;
- topbar;
- dashboard page;
- statistics cards;
- realtime updates.

Display:

- online PCs;
- offline PCs;
- incidents;
- USB statistics.

---

# Validation Checklist

Verify:

- realtime updates work;
- filters work;
- layout responsive;
- no React errors.

---

# STAGE 14 — WORKSTATION MANAGEMENT PAGE

# Goal

Create workstation management UI.

---

# Tasks

Display:

- workstation table;
- online/offline status;
- region;
- OVD;
- last seen;
- agent version.

Add filters.

---

# Validation Checklist

Verify:

- pagination works;
- filters work;
- search works;
- sorting works.

---

# STAGE 15 — INCIDENT MANAGEMENT PAGE

# Goal

Create incident center.

---

# Tasks

Display:

- severity;
- timestamps;
- workstation;
- device;
- resolution status.

Add:

- resolve button;
- comments;
- filtering.

---

# Validation Checklist

Verify:

- incidents update realtime;
- resolve works;
- filters work;
- pagination works.

---

# STAGE 16 — MAP OF BELARUS

# Goal

Display region statistics on map.

---

# Tasks

Use:

- Leaflet;
- GeoJSON.

Display:

- regions;
- incident counts;
- online PCs.

---

# Validation Checklist

Verify:

- map loads;
- regions clickable;
- statistics update;
- no rendering issues.

---

# STAGE 17 — REMOTE ACCESS INTEGRATION

# Goal

Integrate Apache Guacamole.

---

# Tasks

Deploy Guacamole in Docker.

Create backend integration.

Create frontend launch button.

Log remote sessions.

---

# Validation Checklist

Verify:

- remote session starts;
- logs stored;
- permissions enforced;
- session closes correctly.

---

# STAGE 18 — AUDIT LOGGING

# Goal

Track administrator actions.

---

# Tasks

Log:

- login;
- logout;
- role changes;
- remote access;
- device approval;
- device blocking.

---

# Validation Checklist

Verify:

- logs created;
- timestamps correct;
- filtering works.

---

# STAGE 19 — DOCKERIZATION

# Goal

Containerize infrastructure.

---

# Tasks

Create Dockerfiles:

- backend;
- frontend.

Create docker-compose.

Services:

```text
postgres
redis
rabbitmq
backend
frontend
guacamole
```

---

# Validation Checklist

Verify:

- all containers start;
- backend connects to DB;
- frontend opens;
- SignalR works in Docker.

---

# STAGE 20 — SECURITY HARDENING

# Goal

Improve production security.

---

# Tasks

Implement:

- HTTPS;
- secure headers;
- rate limiting;
- refresh token rotation;
- stricter validation.

---

# Validation Checklist

Verify:

- HTTPS works;
- invalid requests blocked;
- tokens rotate correctly.

---

# STAGE 21 — FINAL TESTING

# Goal

Full system testing.

---

# Test Scenarios

# USB

- connect authorized device;
- connect unauthorized device;
- remove device.

---

# Agent

- restart agent;
- disconnect backend;
- reconnect backend.

---

# Frontend

- login/logout;
- filtering;
- realtime updates.

---

# Remote Access

- start session;
- end session;
- verify logs.

---

# Validation Checklist

Verify:

- no crashes;
- no memory leaks;
- no DB errors;
- no websocket failures;
- no frontend console errors.

---

# STAGE 22 — FINAL CLEANUP

# Goal

Prepare diploma-ready project.

---

# Tasks

- remove dead code;
- remove debug logs;
- rename unclear variables;
- improve comments;
- verify architecture consistency.

---

# FINAL DELIVERABLES

Project must include:

```text
/backend
/frontend
/agent
/docker-compose.yml
/README.md
/docs
```

---

# REQUIRED README CONTENT

README must include:

- installation;
- запуск backend;
- запуск frontend;
- запуск agent;
- docker setup;
- environment variables;
- test accounts;
- architecture overview.

---

# AI CODING RULES

AI MUST:

- implement only current stage;
- compile after every stage;
- fix all errors before continuing;
- never skip testing;
- never generate huge files unnecessarily;
- avoid overengineering;
- use modular architecture;
- keep files small and readable.

---

# IMPORTANT

After EACH stage:

1. run project;
2. inspect terminal logs;
3. inspect browser console;
4. inspect backend logs;
5. inspect database;
6. fix all issues;
7. only then continue.

NEVER continue with unresolved errors.