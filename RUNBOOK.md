# OVD Monitoring System — Runbook

## Полный запуск с нуля

### 1. Остановить старые процессы (если были запущены)

```powershell
taskkill /F /IM Api.exe 2>$null
taskkill /F /IM Agent.exe 2>$null
docker stop ovd-frontend 2>$null
```

### 2. Инфраструктура (Docker)

```powershell
cd C:\DP_KIMI
docker compose up -d postgres redis rabbitmq guacd guacamole
```

Запускает:
- PostgreSQL (`localhost:5432`, db: `security_monitoring`)
- Redis (`localhost:6379`)
- RabbitMQ (`localhost:5672`, Management UI `localhost:15672`)
- Guacd + Guacamole (`localhost:8080`)

**⚠️ При первом запуске (или после `docker volume rm`) инициализируйте схему Guacamole:**

```powershell
docker cp C:\DP_KIMI\infrastructure\guacamole\init\001-create-schema.sql ovd-postgres:/tmp/001-create-schema.sql
docker cp C:\DP_KIMI\infrastructure\guacamole\init\002-create-admin-user.sql ovd-postgres:/tmp/002-create-admin-user.sql

docker exec -i ovd-postgres psql -U postgres -d security_monitoring -f /tmp/001-create-schema.sql
docker exec -i ovd-postgres psql -U postgres -d security_monitoring -f /tmp/002-create-admin-user.sql
```

**⚠️ Если Guacamole падает с ошибкой PostgreSQL (empty password):**

```powershell
docker compose rm -f -s guacamole
docker compose up -d guacamole
```

### 3. Backend (порт 5050)

```powershell
cd C:\DP_KIMI\backend\src\Api
dotnet run --urls "http://localhost:5050"
```

- API: `http://localhost:5050`
- Swagger: `http://localhost:5050/swagger`

Backend автоматически применит все EF-миграции при старте (`db.Database.Migrate()`).

**Если backend запущен в Docker:**
```powershell
cd C:\DP_KIMI
docker compose build backend
docker compose up -d backend
```

### 4. Frontend (порт 80)

```powershell
cd C:\DP_KIMI\frontend
docker build -t ovd-frontend:latest .
docker run -d --name ovd-frontend -p 80:80 --rm ovd-frontend:latest
```

- Админ-панель: `http://localhost`

Пересборка после изменений:
```powershell
docker stop ovd-frontend
docker build -t ovd-frontend:latest .
docker run -d --name ovd-frontend -p 80:80 --rm ovd-frontend:latest
```

### 5. Agent

```powershell
cd C:\DP_KIMI\agent
dotnet run
```

Агент подключается к `http://localhost:5050` (указано в `agent/appsettings.json`).

**Важно:** при `dotnet run` MSBuild копирует `appsettings.json` из корня проекта в `bin\Debug\net10.0-windows\`. Чтобы настройки (регион, ОВД, RDP-реквизиты), сохранённые через трей, не затирались — **запускайте агент напрямую:**
```powershell
cd C:\DP_KIMI\agent\bin\Debug\net10.0-windows
.\Agent.exe
```

---

## Тестовые аккаунты

| Логин | Пароль | Роль |
|-------|--------|------|
| `admin` | `admin123` | SuperAdmin |
| `regional` | `regional123` | RegionalAdmin (Минская обл.) |
| `ovd` | `ovd123` | OVDAdmin |
| `auditor` | `auditor123` | Auditor |

**Guacamole:** `guacadmin` / `guacadmin` — `http://localhost:8080/guacamole`

---

## Конфигурация

### Backend (`backend/src/Api/appsettings.json`)

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Database=security_monitoring;Username=postgres;Password=postgres"
  },
  "Jwt": {
    "Secret": "your-super-secret-key-min-32-chars-long!",
    "Issuer": "OvdMonitoring",
    "Audience": "OvdMonitoringClient",
    "AccessTokenExpiryMinutes": 15,
    "RefreshTokenExpiryDays": 7
  },
  "Serilog": {
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft": "Warning",
        "System": "Warning"
      }
    }
  },
  "Guacamole": {
    "Url": "http://localhost:8080/guacamole",
    "RdpUsername": "",
    "RdpPassword": "",
    "HostOverride": ""
  },
  "AllowedHosts": "*"
}
```

**`HostOverride`** — подменяет IP станции при создании RDP-соединения в Guacamole. Полезно при локальной разработке в Docker, когда Guacd не видит реальный IP хоста. Установи `"host.docker.internal"` для Windows + Docker Desktop.

### Frontend (`frontend/.env`)

```env
VITE_API_URL=http://localhost:5050/api/v1
```

### Agent (`agent/appsettings.json`)

```json
{
  "Backend": {
    "Url": "http://localhost:5050",
    "ApiKey": ""
  },
  "Agent": {
    "WorkstationId": "",
    "HeartbeatIntervalSeconds": 30,
    "RegionId": "10000000-0000-0000-0000-000000000005",
    "OvdId": "",
    "RdpUsername": "",
    "RdpPassword": ""
  },
  "Serilog": {
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft": "Warning",
        "System": "Warning"
      }
    }
  }
}
```

---

## Проверка работоспособности

### 1. Backend

```powershell
Invoke-RestMethod -Uri "http://localhost:5050/api/v1/auth/login" -Method POST `
  -ContentType "application/json" -Body '{"username":"admin","password":"admin123"}'
```

Ожидается JSON с `accessToken`.

### 2. USB-устройства (без дубликатов)

1. Запустите backend и agent
2. Вставьте USB-флешку — в консоли агента:
   ```
   Обнаружено уже подключённое USB-устройство: <название>
   ```
3. В админ-панели → «Инциденты» — должен появиться инцидент «Обнаружено USB-устройство"
4. Перезапустите агента — дубликат **не создаётся**

### 3. Shutdown агента из админки

1. «Рабочие станции» → красная иконка «Отключить агента"
2. Статус станции сразу меняется на **Офлайн**
3. Агент завершается в консоли

### 4. Удалённый доступ (Guacamole / RDP)

1. Убедитесь, что на целевой машине включён RDP (порт 3389 открыт, служба `TermService` запущена)
2. В админ-панели → «Рабочие станции» нажмите иконку 🖥️ («Удалённый доступ»)
3. Откроется новая вкладка с Guacamole-клиентом

**Настройка RDP-учётных данных:**
- **Глобальные** — `backend/src/Api/appsettings.json` → `Guacamole`
- **Пер-станционные** — в админке «Редактировать» станцию или в трее агента «Настройки"

**При локальной разработке в Docker (Windows):**
- Установи `HostOverride: "host.docker.internal"` в `appsettings.json`
- Guacd в контейнере не видит реальный IP хоста (`192.168.x.x`), но видит `host.docker.internal`

---

## Сборка

### Backend

```powershell
cd C:\DP_KIMI\backend\src\Api
dotnet publish -c Release -o ..\..\publish
```

### Frontend

```powershell
cd C:\DP_KIMI\frontend
docker build -t ovd-frontend:latest .
```

### Agent

```powershell
cd C:\DP_KIMI\agent
dotnet publish -c Release -o .\publish
```

---

## Миграции БД

**Создать миграцию:**
```powershell
cd C:\DP_KIMI\backend\src\Infrastructure
dotnet ef migrations add <ИмяМиграции> --startup-project ..\Api
```

**Применить вручную:**
```powershell
cd C:\DP_KIMI\backend\src\Infrastructure
dotnet ef database update --startup-project ..\Api
```

Backend при старте автоматически применяет все миграции через `db.Database.Migrate()`.

---

## Диагностика удалённого доступа (Guacamole)

Если при нажатии «Удалённый доступ» появляется ошибка, собери следующие данные:

### 1. Логи backend
В консоли, где запущен `dotnet run`, найди строки с `[INF] Guacamole:` и `[ERR]`.

### 2. Логи Guacd
```powershell
docker logs --tail 50 ovd-guacd
```

### 3. Логи Guacamole (web)
```powershell
docker logs --tail 50 ovd-guacamole
```

### 4. Параметры соединения в БД
```powershell
docker exec -i ovd-postgres psql -U postgres -d security_monitoring -c "SELECT * FROM guacamole_connection_parameter WHERE connection_id = (SELECT MAX(connection_id) FROM guacamole_connection);"
```

### 5. Скриншот ошибки в браузере

### 6. Проверка доступности RDP из Guacd
```powershell
docker exec ovd-guacd nc -z -w 3 host.docker.internal 3389
```
Если вывод `Exit code: 0` — порт доступен. Если `1` — Guacd не может достучаться до хоста (проверь Windows Firewall).

---

## Устранение неполадок

| Проблема | Решение |
|----------|---------|
| Backend падает с `PendingModelChangesWarning` | Создать миграцию: `dotnet ef migrations add <Name> --startup-project ..\Api` |
| `relation "guacamole_connection" does not exist` | Не инициализирована схема Guacamole. Выполнить `001-create-schema.sql` и `002-create-admin-user.sql` в `security_monitoring` |
| Guacamole: `password is an empty string` | Пересоздать контейнер: `docker compose rm -f -s guacamole && docker compose up -d guacamole` |
| `No password has been provided` от Npgsql | Строка подключения в `appsettings.json` не содержит пароль. Проверить `ConnectionStrings:DefaultConnection` |
| Backend не подключается к БД | Проверить `docker compose up -d postgres` и строку подключения |
| Agent: `Connection refused localhost:5050` | Backend не запущен или запущен на другом порту |
| Frontend не видит API (CORS) | Проверить `Program.cs` — должен быть `http://localhost` в `AllowFrontend` |
| Agent не собирается (файл заблокирован) | `taskkill /F /IM Agent.exe`, затем `dotnet build` |
| Дубликаты USB | Проверить, что `UpdatedAt` добавлено в БД (миграция применена) |
| Guacamole не подключается к станции | Проверить RDP на целевой машине (порт 3389, служба `TermService`). Проверить `HostOverride` в `appsettings.json` |
| Настройки агента (регион/ОВД/RDP) сбрасываются | Запускать `Agent.exe` напрямую из `bin\Debug\net10.0-windows\`, а не через `dotnet run` |

---

## Подключение второго (и следующих) агентов в локальной сети

Чтобы подключить дополнительные рабочие станции к одному серверу мониторинга в локальной сети:

### 1. Узнай IP-адрес сервера (где запущен backend)

На сервере выполни:
```powershell
ipconfig
```

Найди IPv4-адрес в локальной сети, например: `192.168.1.10`.

Backend должен слушать не только `localhost`, а все интерфейсы. Убедись, что backend запущен с:
```powershell
dotnet run --urls "http://0.0.0.0:5050"
```

Или если через скрипт — измени в `scripts\start-backend.bat`:
```bat
dotnet run --urls "http://0.0.0.0:5050"
```

### 2. Скопируй агента на целевую машину

На сервере возьми готовую папку:
```
C:\DP_KIMI\agent\dist_new\
```

Скопируй её на второе устройство любым способом (флешка, сеть, RDP). Можно положить, например, в:
```
C:\OVD-Agent\
```

### 3. Настрой `appsettings.json` на второй машине

Открой `appsettings.json` в папке агента и укажи IP сервера:

```json
{
  "Backend": {
    "Url": "http://192.168.1.10:5050"
  },
  "Agent": {
    "HeartbeatIntervalSeconds": 30,
    "RegionId": "",
    "OvdId": "",
    "RdpUsername": "",
    "RdpPassword": ""
  }
}
```

- `RegionId` / `OvdId` — можно оставить пустыми и выбрать потом в GUI
- `RdpUsername` / `RdpPassword` — учётные данные для удалённого доступа к этой станции

### 4. Запусти агента

```powershell
cd C:\OVD-Agent
.\Agent.exe
```

Или просто двойной клик по `Agent.exe`.

### 5. Настрой в GUI

Откроется окно агента:
1. Укажи **Backend URL** (например, `http://192.168.1.10:5050`)
2. Выбери **Регион** и **ОВД** из выпадающих списков
3. При необходимости введи **RDP** логин и пароль
4. Нажми **«Сохранить настройки»**
5. Нажми **«Запустить агента»**

### 6. Проверь в админ-панели

Открой `http://localhost` (или IP сервера) → «Рабочие станции». Новая станция должна появиться в списке со статусом **Online**.

---

### ⚠️ Важно

| Что проверить | Почему |
|---------------|--------|
| **Windows Firewall** на сервере | Должен разрешать входящие подключения на порт **5050** |
| **Windows Firewall** на агенте | Должен разрешать исходящие на порт **5050** |
| **RDP (порт 3389)** | Включён на станции, если планируется удалённый доступ |
| **Уникальный MachineId** | Генерируется автоматически из hostname + MAC. Если клонировать ВМ — смени MAC-адрес или вручную удали `machine.id` рядом с `Agent.exe` |
| **Права администратора** | Для функций блокировки USB агент должен запускаться от имени администратора |

### Добавление ещё одного агента

Повтори шаги 2–6 для каждой новой машины. Каждый агент сам зарегистрируется на сервере и получит уникальный `MachineId`.
