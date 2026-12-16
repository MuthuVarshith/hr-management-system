using HRManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HRManagement.Infrastructure.Persistence.Configurations;

public class LeaveBalanceConfiguration : IEntityTypeConfiguration<LeaveBalance>
{
    public void Configure(EntityTypeBuilder<LeaveBalance> builder)
    {
        builder.ToTable("LeaveBalances");
        builder.HasKey(b => b.Id);

        builder.Property(b => b.LeaveType).HasConversion<int>();

        // Half days exist, so days are decimal rather than int; 5,2 covers any realistic entitlement.
        builder.Property(b => b.EntitledDays).HasPrecision(5, 2);
        builder.Property(b => b.UsedDays).HasPrecision(5, 2);

        // One balance per employee, type and year. Without this a seeding retry would create a
        // second row and double the entitlement.
        builder.HasIndex(b => new { b.EmployeeId, b.LeaveType, b.Year }).IsUnique();

        builder.HasOne(b => b.Employee)
            .WithMany(e => e.LeaveBalances)
            .HasForeignKey(b => b.EmployeeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Ignore(b => b.RemainingDays);
    }
}
