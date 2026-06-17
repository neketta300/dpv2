using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Region> Regions => Set<Region>();
    public DbSet<Ovd> Ovds => Set<Ovd>();
    public DbSet<Workstation> Workstations => Set<Workstation>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<Process> Processes => Set<Process>();
    public DbSet<NetworkInterface> NetworkInterfaces => Set<NetworkInterface>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<RemoteSession> RemoteSessions => Set<RemoteSession>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Role>().HasData(
            new Role { Id = Guid.Parse("11111111-1111-1111-1111-111111111111"), Name = "SuperAdmin", Permissions = "all" },
            new Role { Id = Guid.Parse("22222222-2222-2222-2222-222222222222"), Name = "RegionalAdmin", Permissions = "region" },
            new Role { Id = Guid.Parse("33333333-3333-3333-3333-333333333333"), Name = "OVDAdmin", Permissions = "ovd" },
            new Role { Id = Guid.Parse("44444444-4444-4444-4444-444444444444"), Name = "Auditor", Permissions = "read" }
        );

        modelBuilder.Entity<Region>().HasData(
            new Region { Id = Guid.Parse("10000000-0000-0000-0000-000000000001"), Name = "Брестская область" },
            new Region { Id = Guid.Parse("10000000-0000-0000-0000-000000000002"), Name = "Витебская область" },
            new Region { Id = Guid.Parse("10000000-0000-0000-0000-000000000003"), Name = "Гомельская область" },
            new Region { Id = Guid.Parse("10000000-0000-0000-0000-000000000004"), Name = "Гродненская область" },
            new Region { Id = Guid.Parse("10000000-0000-0000-0000-000000000005"), Name = "Минская область" },
            new Region { Id = Guid.Parse("10000000-0000-0000-0000-000000000006"), Name = "Могилёвская область" },
            new Region { Id = Guid.Parse("10000000-0000-0000-0000-000000000007"), Name = "г. Минск" }
        );
    }
}
