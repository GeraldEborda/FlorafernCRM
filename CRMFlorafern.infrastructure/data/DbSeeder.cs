using System;
using System.Collections.Generic;
using System.Text;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using CRMFlorafern.infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.infrastructure.data;

public static class DbSeeder
{
    public static async Task SeedUsersAsync(CrmDbContext db)
    {
        if (await db.Users.AnyAsync()) return;

        var seeds = new[]
        {
            (First: "System", Last: "Administrator", Username: "superadmin", Email: "superadmin@florafern.ph", Role: UserRole.SuperAdmin, Password: "Admin@123"),
            (First: "Elena",  Last: "Reyes",         Username: "owner",      Email: "elena@florafern.ph",    Role: UserRole.Owner,      Password: "Owner@123"),
            (First: "Ramon",  Last: "Cruz",          Username: "manager",    Email: "ramon@florafern.ph",    Role: UserRole.Manager,    Password: "Manager@123"),
            (First: "Carla",  Last: "Mendoza",       Username: "florist",    Email: "carla@florafern.ph",    Role: UserRole.Florist,    Password: "Florist@123"),
        };

        foreach (var s in seeds)
        {
            var (hash, salt) = PasswordHasher.Hash(s.Password);
            db.Users.Add(new User
            {
                FirstName = s.First,
                LastName = s.Last,
                Username = s.Username,
                Email = s.Email,
                Role = s.Role,
                PasswordHash = hash,
                PasswordSalt = salt,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync();
    }
}