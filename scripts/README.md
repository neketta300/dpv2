# OVD Monitoring System — Launch Scripts

All scripts are Windows `.bat` files. Just double-click to run.

## Available Scripts

| Script | What it does |
|--------|-------------|
| `start-backend.bat` | Starts the ASP.NET Core API at `http://localhost:5050` |
| `start-frontend.bat` | Starts the React dev server at `http://localhost:5173` |
| `start-all.bat` | Starts **both** backend and frontend in separate windows |
| `start-docker.bat` | Starts the infrastructure stack (PostgreSQL, Redis, RabbitMQ, Guacamole) |
| `stop-all.bat` | Stops everything: backend, frontend, and Docker containers |

## Quick Start

1. Start infrastructure (run once):
   ```
   start-docker.bat
   ```

2. Start the application:
   ```
   start-all.bat
   ```

3. Open in browser:
   - Frontend: http://localhost:5173
   - API Swagger: http://localhost:5050/swagger

4. Stop everything when done:
   ```
   stop-all.bat
   ```

## How stop-all.bat works

- Kills the process using port `5050` (backend)
- Kills the process using port `5173` (frontend)
- Closes any CMD windows titled `OVD Backend` or `OVD Frontend`
- Runs `docker compose down` to stop containers
