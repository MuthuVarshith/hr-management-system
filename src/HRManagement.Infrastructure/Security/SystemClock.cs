using HRManagement.Application.Interfaces;

namespace HRManagement.Infrastructure.Security;

public class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
