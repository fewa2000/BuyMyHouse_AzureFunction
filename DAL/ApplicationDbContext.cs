using Microsoft.EntityFrameworkCore;
using Domain;

namespace DAL
{
    public class ApplicationDbContext : DbContext
    {
        public DbSet<House> Houses { get; set; }
        public DbSet<Customer> Customers { get; set; }
        public DbSet<MortgageApplication> MortgageApplications { get; set; }
        public DbSet<MortgageOffer> MortgageOffers { get; set; }

        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        public ApplicationDbContext()
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // House configuration
            modelBuilder.Entity<House>(entity =>
            {
                entity.HasKey(h => h.HouseId);
                entity.Property(h => h.Price).HasColumnType("decimal(18,2)");
                entity.Property(h => h.Address).IsRequired().HasMaxLength(500);
                entity.Property(h => h.Description).HasMaxLength(2000);
            });

            // Customer configuration
            modelBuilder.Entity<Customer>(entity =>
            {
                entity.HasKey(c => c.CustomerId);
                entity.Property(c => c.FirstName).IsRequired().HasMaxLength(100);
                entity.Property(c => c.LastName).IsRequired().HasMaxLength(100);
                entity.Property(c => c.Email).IsRequired().HasMaxLength(256);
                entity.Property(c => c.AnnualIncome).HasColumnType("decimal(18,2)");
                entity.Property(c => c.MonthlyExpenses).HasColumnType("decimal(18,2)");
                entity.HasIndex(c => c.Email).IsUnique();
            });

            // MortgageApplication configuration
            modelBuilder.Entity<MortgageApplication>(entity =>
            {
                entity.HasKey(m => m.ApplicationId);
                entity.Property(m => m.LoanAmount).HasColumnType("decimal(18,2)");
                entity.Property(m => m.InterestRate).HasColumnType("decimal(5,2)");
                entity.Property(m => m.MonthlyPayment).HasColumnType("decimal(18,2)");
                entity.Property(m => m.DownPayment).HasColumnType("decimal(18,2)");

                entity.HasOne(m => m.House)
                    .WithMany(h => h.MortgageApplications)
                    .HasForeignKey(m => m.HouseId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(m => m.Customer)
                    .WithMany(c => c.MortgageApplications)
                    .HasForeignKey(m => m.CustomerId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // MortgageOffer configuration
            modelBuilder.Entity<MortgageOffer>(entity =>
            {
                entity.HasKey(o => o.OfferId);
                entity.Property(o => o.OfferedLoanAmount).HasColumnType("decimal(18,2)");
                entity.Property(o => o.OfferedInterestRate).HasColumnType("decimal(5,2)");
                entity.Property(o => o.OfferedMonthlyPayment).HasColumnType("decimal(18,2)");
                entity.Property(o => o.TotalRepaymentAmount).HasColumnType("decimal(18,2)");

                entity.HasOne(o => o.MortgageApplication)
                    .WithOne(m => m.MortgageOffer)
                    .HasForeignKey<MortgageOffer>(o => o.ApplicationId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
