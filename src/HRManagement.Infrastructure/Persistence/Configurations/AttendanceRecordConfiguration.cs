using HRManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HRManagement.Infrastructure.Persistence.Configurations;

public class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> builder)
    {
        builder.ToTable("AttendanceRecords");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Status).HasConversion<int>();

        // One record per employee per day, enforced in the database so a duplicate check-in
        // cannot slip through two concurrent requests.
        builder.HasIndex(a => new { a.EmployeeId, a.WorkDate }).IsUnique();

        builder.HasOne(a => a.Employee)
            .WithMany(e => e.AttendanceRecords)
            .HasForeignKey(a => a.EmployeeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Ignore(a => a.HoursWorked);
        builder.Ignore(a => a.IsClosed);
    }
}
