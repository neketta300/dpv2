# AI DEVELOPMENT SPECIFICATION
# Централизованная система мониторинга и блокировки периферийных устройств для ОВД РБ

---

# 1. PROJECT OVERVIEW

## Project Name

Centralized Workstation Monitoring and Peripheral Device Control System for Belarus Internal Affairs Departments (ОВД РБ)

---

## Project Goal

Develop an enterprise-grade centralized security monitoring system for Windows workstations.

The system must:

- detect unauthorized peripheral device connections;
- monitor workstation activity;
- block unauthorized devices;
- notify administrators and users;
- provide centralized management through a web dashboard;
- provide remote access capabilities;
- work inside a closed local network infrastructure.

---

# 2. SYSTEM ARCHITECTURE

The system consists of 4 major components:

```text
[ Windows Agent ]
        |
 HTTPS + SignalR
        |
[ ASP.NET Core Backend ]
        |
 ------------------------------------------------
 |                     |                        |
PostgreSQL           Redis                 RabbitMQ
        |
        |
[ React Admin Panel ]
```

---

# 3. TECH STACK

# 3.1 Agent (Windows Workstation)

## Language

- C#
- .NET 8

## Type

- Windows Service
- Worker Service

## Responsibilities

- monitor USB devices;
- monitor PCI-E devices;
- monitor network adapters;
- monitor running processes;
- block unauthorized USB devices;
- send incidents to backend;
- receive commands from backend;
- display Windows notifications.

## Libraries / APIs

| Purpose | Technology |
|---|---|
| Windows Service | .NET Worker Service |
| USB Monitoring | WMI + ManagementEventWatcher |
| Device Control | Windows Registry + Group Policy |
| Process Monitoring | System.Diagnostics |
| Notifications | Microsoft.Toolkit.Uwp.Notifications |
| Logging | Serilog |
| Realtime | SignalR Client |
| HTTP API | HttpClient |

---

# 3.2 Backend

## Language

- C#
- ASP.NET Core 8

## Responsibilities

- REST API;
- SignalR realtime hub;
- authentication;
- authorization;
- workstation management;
- incident management;
- remote access management;
- notification system;
- statistics aggregation.

## Libraries

| Purpose | Technology |
|---|---|
| API | ASP.NET Core Web API |
| ORM | Entity Framework Core |
| Auth | JWT |
| Realtime | SignalR |
| Queue | RabbitMQ |
| Cache | Redis |
| Logging | Serilog |
| Validation | FluentValidation |
| API Docs | Swagger |

---

# 3.3 Frontend (Admin Panel)

## Framework

- React
- TypeScript
- Vite

## Responsibilities

- dashboard;
- workstation monitoring;
- incident monitoring;
- realtime updates;
- filtering;
- statistics;
- map visualization;
- remote access UI.

## Libraries

| Purpose | Technology |
|---|---|
| UI | MUI |
| State | Redux Toolkit |
| API | Axios |
| Charts | Recharts |
| Tables | MUI DataGrid |
| Realtime | SignalR Client |
| Routing | React Router |
| Maps | Leaflet |

---

# 3.4 Database

## Main DB

- PostgreSQL

## Cache

- Redis

## Queue

- RabbitMQ

---

# 4. MAIN FUNCTIONALITY

# 4.1 USB Monitoring

The agent must detect:

- USB insertion;
- USB removal;
- USB storage devices;
- USB HID devices;
- serial number;
- VID/PID;
- manufacturer;
- device name;
- connection timestamp.

---

# 4.2 USB Blocking

The system must support:

- whitelist mode;
- blacklist mode;
- automatic blocking;
- manual administrator approval.

Unauthorized devices must be blocked automatically.

Implementation method:

- Windows Registry;
- Group Policy;
- Device installation restrictions.

DO NOT implement kernel drivers.

---

# 4.3 PCI-E Monitoring

Track:

- GPUs;
- network adapters;
- storage controllers;
- newly connected PCI-E devices.

---

# 4.4 Network Monitoring

Track:

- Ethernet adapters;
- Wi-Fi adapters;
- MAC addresses;
- IP addresses;
- VPN interfaces;
- adapter state changes.

---

# 4.5 Process Monitoring

Track:

- process start;
- process stop;
- process path;
- process owner;
- PID;
- parent PID;
- timestamp.

Store process history for 3 days.

---

# 4.6 Notifications

# Admin Notifications

Send realtime notifications through SignalR.

Examples:

- unauthorized USB connected;
- blocked device;
- suspicious process;
- workstation offline.

---

# User Notifications

Display Windows notifications locally.

Examples:

```text
Unauthorized USB device detected.
Device has been blocked by security policy.
```

---

# 4.7 Remote Access

Use:

- Apache Guacamole

DO NOT implement custom RDP/VNC protocol.

Backend must store:

- remote session logs;
- administrator actions;
- timestamps.

---

# 4.8 Dashboard

The admin dashboard must display:

- online workstations;
- offline workstations;
- incident statistics;
- USB activity;
- process activity;
- region statistics;
- OVD statistics;
- map visualization.

---

# 4.9 Filters

Support filtering by:

- region;
- OVD;
- workstation status;
- incident severity;
- device type;
- time range;
- user;
- workstation name.

---

# 5. REGIONS OF BELARUS

System must support:

- Brest Region;
- Vitebsk Region;
- Gomel Region;
- Grodno Region;
- Minsk Region;
- Mogilev Region;
- Minsk City.

Each workstation belongs to:

- region;
- OVD department.

---

# 6. USER ROLES

# Super Admin

Access to all regions and all systems.

---

# Regional Admin

Access only to assigned region.

---

# OVD Admin

Access only to assigned OVD.

---

# Auditor

Read-only access.

---

# 7. SECURITY REQUIREMENTS

# Authentication

Use:

- JWT Access Token;
- Refresh Token.

---

# Password Storage

Use:

- BCrypt.

---

# Transport Security

Use:

- HTTPS;
- TLS.

---

# Logging

All administrator actions must be logged.

Examples:

- login;
- logout;
- remote connection;
- device approval;
- device blocking;
- role changes.

---

# 8. DATABASE ENTITIES

# Users

```text
id
username
password_hash
role_id
region_id
ovd_id
created_at
```

---

# Roles

```text
id
name
permissions
```

---

# Regions

```text
id
name
```

---

# OVDs

```text
id
region_id
name
```

---

# Workstations

```text
id
hostname
ip_address
mac_address
region_id
ovd_id
status
last_seen
agent_version
```

---

# Devices

```text
id
workstation_id
type
name
serial_number
vendor_id
product_id
status
created_at
```

---

# Incidents

```text
id
workstation_id
device_id
severity
type
description
created_at
resolved_at
```

---

# Processes

```text
id
workstation_id
pid
parent_pid
name
path
user
started_at
ended_at
```

---

# AuditLogs

```text
id
user_id
action
entity_type
entity_id
timestamp
ip_address
```

---

# RemoteSessions

```text
id
admin_id
workstation_id
started_at
ended_at
status
```

---

# 9. API DESIGN

Use REST API.

Base route:

```text
/api/v1
```

---

# Example Routes

## Auth

```text
POST /auth/login
POST /auth/refresh
POST /auth/logout
```

---

## Workstations

```text
GET /workstations
GET /workstations/{id}
PATCH /workstations/{id}
```

---

## Incidents

```text
GET /incidents
GET /incidents/{id}
POST /incidents
PATCH /incidents/{id}/resolve
```

---

## Devices

```text
GET /devices
POST /devices/approve
POST /devices/block
```

---

## Processes

```text
GET /processes
```

---

# 10. REALTIME EVENTS

Use SignalR.

Realtime events:

```text
device_connected
device_blocked
incident_created
workstation_online
workstation_offline
process_started
```

---

# 11. MAP VISUALIZATION

Use:

- Leaflet;
- SVG/GeoJSON map of Belarus.

Display:

- regions;
- OVDs;
- workstation counts;
- incident counts;
- online/offline status.

---

# 12. DATA RETENTION

# Process History

Store for:

- 3 days.

---

# Incident History

Store for:

- unlimited time.

---

# Audit Logs

Store for:

- unlimited time.

---

# 13. DEPLOYMENT

# Backend Server

Recommended OS:

- Ubuntu Server 24.04

---

# Containerization

Use:

- Docker;
- Docker Compose.

---

# Containers

```text
backend
frontend
postgres
redis
rabbitmq
guacamole
```

---

# 14. NON-FUNCTIONAL REQUIREMENTS

# Performance

- support minimum 1000 connected agents;
- incident delivery time < 2 seconds;
- 24/7 operation.

---

# Reliability

- automatic reconnect;
- backend retry logic;
- offline buffering on agent side.

---

# Scalability

Architecture must support horizontal scaling.

---

# Maintainability

Use clean architecture principles.

---

# 15. PROJECT STRUCTURE

# Backend

```text
/backend
    /src
        /Api
        /Application
        /Domain
        /Infrastructure
```

---

# Frontend

```text
/frontend
    /src
        /pages
        /components
        /features
        /services
        /store
```

---

# Agent

```text
/agent
    /Services
    /Monitors
    /Notifications
    /Communication
    /Policies
```

---

# 16. DEVELOPMENT RULES FOR AI CODING

# General Rules

- write production-style code;
- use clean architecture;
- avoid monolithic files;
- use dependency injection;
- use async/await everywhere possible;
- add logging;
- add validation;
- add DTOs;
- use repository pattern;
- use SOLID principles.

---

# Backend Rules

- separate controllers/services/repositories;
- use EF Core migrations;
- use FluentValidation;
- use JWT auth middleware;
- use SignalR hubs.

---

# Frontend Rules

- use feature-based structure;
- use TypeScript strictly;
- avoid prop drilling;
- use Redux Toolkit;
- use reusable components.

---

# Agent Rules

- service must auto-start;
- reconnect automatically;
- work in background silently;
- buffer events while offline;
- send events after reconnect.

---

# 17. FUTURE FEATURES (NOT REQUIRED FOR MVP)

- Active Directory integration;
- Linux agent;
- antivirus integration;
- behavioral analysis;
- SIEM integration;
- ML anomaly detection;
- digital signatures;
- file integrity monitoring.

---

# 18. MVP PRIORITIES

# HIGH PRIORITY

- authentication;
- workstation registration;
- USB monitoring;
- USB blocking;
- process monitoring;
- incident creation;
- dashboard;
- realtime notifications;
- map visualization.

---

# MEDIUM PRIORITY

- PCI-E monitoring;
- advanced statistics;
- remote access integration.

---

# LOW PRIORITY

- advanced analytics;
- SIEM export;
- ML detection.

---

# 19. TARGET STYLE

The system must look like:

- enterprise security software;
- SOC dashboard;
- government-grade monitoring platform.

UI style:

- dark theme;
- clean layout;
- data-centric;
- minimalistic;
- realtime-focused.

---

# 20. IMPORTANT IMPLEMENTATION NOTES

- DO NOT implement kernel drivers.
- DO NOT implement custom remote desktop protocols.
- DO NOT use Firebase.
- DO NOT use Electron.
- DO NOT use MongoDB as primary database.
- DO NOT use microservices for MVP.
- DO NOT overengineer architecture.

---

# FINAL GOAL

Build a realistic enterprise workstation monitoring system suitable for:

- bachelor diploma project;
- government infrastructure simulation;
- centralized workstation security management.