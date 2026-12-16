using HRManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HRManagement.Infrastructure.Persistence.Configurations;

public class LeaveRequestConfiguration : IEntityTypeConfiguration<LeaveRequest>
{
    public void Configure(EntityTypeBuilder<LeaveRequest> builder)
    {
        builder.ToTable("LeaveRequests");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.LeaveType).HasConversion<int>();
        builder.Property(r => r.Status).HasConversion<int>();
        builder.Property(r => r.Reason).IsRequired().HasMaxLength(500);
        builder.Property(r => r.DecisionNote).HasMaxLength(500);

        builder.HasOne(r => r.Employee)
            .WithMany(e => e.LeaveRequests)
            .HasForeignKey(r => r.EmployeeId)
            .OnDelete(DeleteBehavior.Cascade);

        // Overlap checks and history both filter on employee and date range.
        builder.HasIndex(r => new { r.EmployeeId, r.StartDate, r.EndDate });
        builder.HasIndex(r => r.Status);

        // WorkingDays is derived from the dates, so storing it would let the two disagree.
        builder.Ignore(r => r.WorkingDays);
        builder.Ignore(r => r.IsOpen);
    }
}
