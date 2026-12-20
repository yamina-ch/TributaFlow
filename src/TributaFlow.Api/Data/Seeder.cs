using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TributaFlow.Api.Domain;
using TributaFlow.Api.Services;

namespace TributaFlow.Api.Data;

/// <summary>Invented people and bills for the demo. "Vallmar" does not exist.</summary>
public static class Seeder
{
    public static async Task SeedAsync(AppDb db, IPasswordHasher<User> hasher, Clock clock, string password)
    {
        if (await db.Users.CountAsync() > 0) return;

        User NewUser(string email, string name, Role role)
        {
            var user = new User { Email = email, FullName = name, Role = role };
            user.PasswordHash = hasher.HashPassword(user, password);
            db.Users.Add(user);
            return user;
        }

        var lucia = NewUser("lucia@vallmar.test", "Lucía Ferrer", Role.Citizen);
        var marc = NewUser("marc@vallmar.test", "Marc Soler", Role.Citizen);
        NewUser("nora@vallmar.test", "Nora Vidal", Role.Agent);
        NewUser("ivan@vallmar.test", "Iván Costa", Role.Agent);
        NewUser("tomas@vallmar.test", "Tomás Rey", Role.Supervisor);

        var today = clock.Today.ToDateTime(TimeOnly.MinValue);
        var counter = 0;

        Bill NewBill(User citizen, string concept, decimal amount, int dueInDays, int? notifiedDaysAgo = null)
        {
            var due = today.AddDays(dueInDays);
            var bill = new Bill
            {
                BillNumber = $"VLM-{due.Year}-{++counter:D4}",
                Citizen = citizen,
                Concept = concept,
                FiscalYear = due.Year,
                Amount = amount,
                DueDate = due,
                EnforcementNotifiedOn = notifiedDaysAgo is null ? null : today.AddDays(-notifiedDaysAgo.Value)
            };
            db.Bills.Add(bill);
            return bill;
        }

        void Pay(Bill bill, int daysAgo)
        {
            bill.Status = BillStatus.Paid;
            bill.Payments.Add(new Payment { Principal = bill.Amount, PaidAt = clock.UtcNow.AddDays(-daysAgo) });
        }

        // One bill in each phase, so the demo shows every surcharge.
        NewBill(lucia, "IBI urbana - Calle del Faro, 12", 412.60m, 25);
        NewBill(lucia, "Tasa de basura - Calle del Faro, 12", 96.40m, -12);
        NewBill(lucia, "Impuesto de vehículos - Turismo", 134.20m, -45, 0);
        NewBill(marc, "Tasa de vado - Avenida del Puerto, 3", 188.00m, -160, 95);
        var paidTwice = NewBill(lucia, "IBI rústica - Partida Les Salines", 73.15m, -70);
        Pay(paidTwice, 80);
        Pay(paidTwice, 78);
        var soldCar = NewBill(marc, "Impuesto de vehículos - Motocicleta", 58.90m, -60);
        Pay(soldCar, 65);
        NewBill(marc, "IBI urbana - Plaza Mayor, 7", 538.25m, -8);
        NewBill(marc, "Tasa de basura - Plaza Mayor, 7", 96.40m, 40);

        void NewClaim(Bill bill, string subject, string body, int daysAgo)
        {
            var claim = new Claim
            {
                Bill = bill, Citizen = bill.Citizen, Subject = subject, Body = body,
                Status = ClaimStatus.Pending, CreatedAt = clock.UtcNow.AddDays(-daysAgo)
            };
            claim.History.Add(new ClaimHistory
            {
                User = bill.Citizen, Action = "Reclamación creada",
                ToStatus = ClaimStatus.Pending, CreatedAt = claim.CreatedAt
            });
            db.Claims.Add(claim);
        }

        NewClaim(paidTwice, "He pagado dos veces",
            "Hola, el banco me ha cobrado dos veces el mismo recibo. Quiero que me devuelvan el segundo pago.", 3);
        NewClaim(soldCar, "La moto ya no es mía",
            "Vendí la motocicleta el año pasado y ya no soy el propietario. No debería pagar este impuesto.", 1);

        await db.SaveChangesAsync();
    }
}
