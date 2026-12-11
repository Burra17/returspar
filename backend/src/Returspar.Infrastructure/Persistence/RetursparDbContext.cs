using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Returspar.Application.Auth;
using Returspar.Domain.Bearings;
using Returspar.Domain.Customers;
using Returspar.Domain.Orders;
using Returspar.Infrastructure.Auth;

namespace Returspar.Infrastructure.Persistence;

// IdentityDbContext ger tabellerna för användare, roller och kopplingen mellan dem.
public class RetursparDbContext(DbContextOptions<RetursparDbContext> options, ICurrentUser currentUser)
    : IdentityDbContext<AppUser>(options)
{
    // Läses av filtret vid varje fråga, så att varje anrop filtreras på sin egen användare. Kräver en ny
    // DbContext per anrop (AddDbContext). Byt inte till AddDbContextPool: då delas ICurrentUser mellan anrop.
    private bool SeesAllCustomers => currentUser.SeesAllCustomers;
    private int? CurrentCustomerId => currentUser.CustomerId;

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<ReturnOrder> ReturnOrders => Set<ReturnOrder>();
    public DbSet<BearingType> BearingTypes => Set<BearingType>();
    public DbSet<OrderView> OrderViews => Set<OrderView>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        ConfigureOrders(modelBuilder);

        // US-1.2, MB-1: en kund ser bara sitt eget företags ordrar, i varje fråga, även om någon glömmer en Where.
        // Personal ser allt. Alla andra, även en kund utan företag i sin token, har CurrentCustomerId null och ser inget.
        modelBuilder.Entity<ReturnOrder>()
            .HasQueryFilter(o => SeesAllCustomers || o.CustomerId == CurrentCustomerId);

        modelBuilder.Entity<Customer>(customer =>
        {
            customer.Property(c => c.Name).HasMaxLength(200);
            customer.HasIndex(c => c.Name).IsUnique();
        });

        modelBuilder.Entity<RefreshToken>(token =>
        {
            token.Property(t => t.TokenHash).HasMaxLength(64);
            token.HasIndex(t => t.TokenHash).IsUnique();
            token.HasIndex(t => t.FamilyId);
            token.HasOne<AppUser>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // Mätvärde 2: kundens öppningar. Översikten frågar per order, därav indexet.
        modelBuilder.Entity<OrderView>(view =>
        {
            view.HasOne<ReturnOrder>().WithMany().HasForeignKey(v => v.ReturnOrderId).OnDelete(DeleteBehavior.Cascade);
            view.HasOne<AppUser>().WithMany().HasForeignKey(v => v.UserId).OnDelete(DeleteBehavior.Restrict);
            view.HasIndex(v => v.ReturnOrderId);
        });

        modelBuilder.Entity<AppUser>()
            .HasOne(u => u.Customer)
            .WithMany()
            .HasForeignKey(u => u.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureOrders(ModelBuilder modelBuilder)
    {
        // Ordernumret sätts av databasen: RO-1001, RO-1002 ... Två ordrar kan aldrig få samma nummer.
        modelBuilder.HasSequence<int>("order_numbers").StartsAt(1001);

        modelBuilder.Entity<ReturnOrder>(order =>
        {
            order.Property(o => o.OrderNumber).HasMaxLength(20).HasDefaultValueSql("'RO-' || nextval('order_numbers')");
            order.HasIndex(o => o.OrderNumber).IsUnique();
            order.Property(o => o.ContactPerson).HasMaxLength(ReturnOrder.ContactPersonMaxLength);
            order.Property(o => o.CustomerReference).HasMaxLength(ReturnOrder.CustomerReferenceMaxLength);
            order.HasOne<Customer>().WithMany().HasForeignKey(o => o.CustomerId).OnDelete(DeleteBehavior.Restrict);
            order.HasOne<AppUser>().WithMany().HasForeignKey(o => o.CreatedById).OnDelete(DeleteBehavior.Restrict);
            order.HasMany(o => o.Bearings).WithOne().HasForeignKey(b => b.ReturnOrderId);
            order.Navigation(o => o.Bearings).UsePropertyAccessMode(PropertyAccessMode.Field);
            order.HasOne<AppUser>().WithMany().HasForeignKey(o => o.ReceivedById).OnDelete(DeleteBehavior.Restrict);

            // Postgres xmin som version: två tekniker som tar emot samma order samtidigt ger en vinnare och
            // en DbUpdateConcurrencyException för den andra (US-2.1, 409).
            order.Property<uint>("Version").IsRowVersion();
        });

        modelBuilder.Entity<Bearing>(bearing =>
        {
            bearing.Property(b => b.Size).HasMaxLength(Bearing.SizeMaxLength);
            bearing.Property(b => b.SerialNumber).HasMaxLength(Bearing.SerialNumberMaxLength);
            bearing.Property(b => b.Status).HasConversion<string>().HasMaxLength(30);
            bearing.HasIndex(b => new { b.ReturnOrderId, b.SerialNumber }).IsUnique();
            bearing.HasOne<BearingType>().WithMany().HasForeignKey(b => b.BearingTypeId).OnDelete(DeleteBehavior.Restrict);
            bearing.Property(b => b.ReceiptComment).HasMaxLength(Bearing.ReceiptCommentMaxLength);
            bearing.HasOne<AppUser>().WithMany().HasForeignKey(b => b.OwnerId).OnDelete(DeleteBehavior.Restrict);

            // Arbetskön (US-2.4) frågar på status och ägare. Lagret tas emot innan det startas, så ReceivedAt
            // finns med för sorteringen.
            bearing.HasIndex(b => new { b.Status, b.OwnerId, b.ReceivedAt });

            // xmin som version, som på ordern: två tekniker som startar samma lager samtidigt ger en vinnare.
            bearing.Property<uint>("Version").IsRowVersion();
            bearing.HasMany(b => b.StatusChanges).WithOne().HasForeignKey(c => c.BearingId);
            bearing.Navigation(b => b.StatusChanges).UsePropertyAccessMode(PropertyAccessMode.Field);
            bearing.HasMany(b => b.Decisions).WithOne().HasForeignKey(d => d.BearingId);
            bearing.Navigation(b => b.Decisions).UsePropertyAccessMode(PropertyAccessMode.Field);
            bearing.Ignore(b => b.CurrentDecision);
        });

        modelBuilder.Entity<Decision>(decision =>
        {
            decision.Property(d => d.Outcome).HasConversion<string>().HasMaxLength(30);
            // Skadetyperna läses bara tillsammans med beslutet, så de sparas som en text[]-kolumn på raden
            // i stället för en egen tabell (docs/06).
            decision.PrimitiveCollection(d => d.DamageTypes).ElementType().HasConversion<string>();
            decision.Property(d => d.DeviationReason).HasMaxLength(Decision.ReasonMaxLength);
            decision.Property(d => d.CustomerComment).HasMaxLength(Decision.CommentMaxLength);
            decision.Property(d => d.InternalComment).HasMaxLength(Decision.CommentMaxLength);
            decision.HasOne<AppUser>().WithMany().HasForeignKey(d => d.DecidedById).OnDelete(DeleteBehavior.Restrict);
            // Högst ett gällande beslut per lager, även om två anrop skulle hinna igenom samtidigt.
            decision.HasIndex(d => d.BearingId).IsUnique().HasFilter("\"IsCurrent\"");
        });

        modelBuilder.Entity<StatusChange>(change =>
        {
            change.Property(c => c.FromStatus).HasConversion<string>().HasMaxLength(30);
            change.Property(c => c.ToStatus).HasConversion<string>().HasMaxLength(30);
            change.HasOne<AppUser>().WithMany().HasForeignKey(c => c.ChangedById).OnDelete(DeleteBehavior.Restrict);
            change.HasIndex(c => new { c.BearingId, c.ChangedAt });
        });

        // Lagertyperna är referensdata, lika lokalt, i testerna och i drift. Påhittade typer och vikter.
        modelBuilder.Entity<BearingType>(type =>
        {
            type.Property(t => t.Name).HasMaxLength(50);
            type.HasIndex(t => t.Name).IsUnique();
            type.Property(t => t.WeightKg).HasPrecision(8, 3);
            type.HasData(
                new BearingType { Id = 1, Name = "6205 Spårkullager", WeightKg = 0.13m },
                new BearingType { Id = 2, Name = "6310 Spårkullager", WeightKg = 1.05m },
                new BearingType { Id = 3, Name = "32212 Koniskt rullager", WeightKg = 1.2m },
                new BearingType { Id = 4, Name = "NU 2214 Cylindriskt rullager", WeightKg = 1.6m },
                new BearingType { Id = 5, Name = "22220 Sfäriskt rullager", WeightKg = 3.2m },
                new BearingType { Id = 6, Name = "23140 Sfäriskt rullager", WeightKg = 21.5m });
        });
    }
}
