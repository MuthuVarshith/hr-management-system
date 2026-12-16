using HRManagement.Application.Interfaces;
using HRManagement.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace HRManagement.Api.Controllers;

public abstract class HrControllerBase : ControllerBase
{
    protected readonly ICurrentUser CurrentUser;

    protected HrControllerBase(ICurrentUser currentUser) => CurrentUser = currentUser;

    /// <summary>
    /// Resolves whose records a request may touch. Omitting the id means "mine"; naming someone
    /// else is allowed only for HR and Admin. Without this an employee could read any colleague's
    /// leave history simply by changing the number in the URL.
    /// </summary>
    protected int ResolveEmployeeId(int? requestedEmployeeId)
    {
        var self = CurrentUser.EmployeeId;

        if (requestedEmployeeId is null)
        {
            return self ?? throw new ForbiddenException("This account is not linked to an employee record.");
        }

        var isPrivileged = User.IsInRole("HR") || User.IsInRole("Admin");

        if (requestedEmployeeId == self || isPrivileged)
        {
            return requestedEmployeeId.Value;
        }

        throw new ForbiddenException("You may only access your own records.");
    }
}
