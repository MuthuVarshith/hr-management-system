using HRManagement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HRManagement.Infrastructure.Persistence.Configurations;

public class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("Employees");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.EmployeeNumber).IsRequired().HasMaxLength(32);
        builder.Property(e => e.FirstName).IsRequired().HasMaxLength(80);
        builder.Property(e => e.LastName).IsRequired().HasMaxLength(80);
        builder.Property(e => e.Email).IsRequired().HasMaxLength(256);
        builder.Property(e => e.Phone).HasMaxLength(32);
        builder.Property(e => e.Designation).IsRequired().HasMaxLength(120);
        builder.Property(e => e.Status).HasConversion<int>();

        builder.HasIndex(e => e.EmployeeNumber).IsUnique();
        builder.HasIndex(e => e.Email).IsUnique();

        // Searching and filtering by department is the most common query in this system.
        builder.HasIndex(e => e.DepartmentId);

        builder.HasOne(e => e.Department)
            .WithMany(d => d.Employees)
            .HasForeignKey(e => e.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Ignore(e => e.FullName);
        builder.Ignore(e => e.IsEmployed);
    }
}
