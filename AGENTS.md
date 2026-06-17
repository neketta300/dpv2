# OVD Monitoring System — Agent Guidelines

## Project Context

This is a **Centralized Workstation Monitoring and Peripheral Device Control System** for Belarus Internal Affairs Departments (ОВД РБ). It is an enterprise-grade security monitoring platform designed as a bachelor diploma project and government infrastructure simulation.

## Development Approach

### Iterative Only

- Implement **ONE stage at a time** according to `steps.md`
- Never generate the entire project in one step
- Compile and test after every stage
- Fix all errors before proceeding to the next stage

### Stage Order

1. Project structure
2. Database initialization
3. Authentication
4. Role-based access control
5. Frontend authentication
6. Workstation registration
7. SignalR realtime
8. USB monitoring
9. USB blocking
10. Windows notifications
11. Process monitoring
12. Network monitoring
13. Dashboard UI
14. Workstation management page
15. Incident management page
16. Map of Belarus
17. Remote access (Guacamole)
18. Audit logging
19. Dockerization
20. Security hardening
21. Final testing
22. Cleanup

## Code Quality Rules

- Write production-style code
- Use Clean Architecture for backend
- Use feature-based structure for frontend
- Use dependency injection everywhere
- Use async/await for all I/O operations
- Add logging (Serilog) to all services
- Add validation (FluentValidation)
- Use DTOs, never expose entities directly
- Use repository pattern
- Follow SOLID principles
- Keep files small and readable
- Avoid overengineering

## Technology Constraints

- DO NOT implement kernel drivers
- DO NOT implement custom RDP/VNC protocols
- DO NOT use Firebase
- DO NOT use Electron
- DO NOT use MongoDB as primary database
- DO NOT use microservices for MVP

## Testing Requirements

After EACH stage:
1. Run the project
2. Inspect terminal logs
3. Inspect browser console
4. Inspect backend logs
5. Inspect database state
6. Fix all issues
7. Only then continue

## Verification Checklist

Before moving to next stage, verify:
- [ ] No compilation errors
- [ ] No runtime errors
- [ ] Database migrations succeed
- [ ] API endpoints work
- [ ] SignalR connection is stable
- [ ] Frontend renders without React errors
- [ ] No memory leaks

## Communication Style

- Use Russian for user-facing content (UI, notifications, documentation)
- Use English for code, comments, and technical documentation
- Keep explanations concise
- Focus on actionable changes
