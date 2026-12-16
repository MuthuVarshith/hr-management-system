using HRManagement.Application.DTOs;
using HRManagement.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRManagement.Api.Controllers;

[ApiController]
[Route("api/leave")]
[Authorize]
[Produces("application/json")]
public class LeaveController : HrControllerBase
{
    private readonly ILeaveService _leave;

    public LeaveController(ILeaveService leave, ICurrentUser currentUser) : base(currentUser) => _leave = leave;

    /// <summary>Applies for leave. HR and Admin may file on another employee's behalf.</summary>
    [HttpPost("requests")]
    [ProducesResponseType(typeof(LeaveRequestResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<LeaveRequestResponse>> Apply(
        CreateLeaveRequest request, [FromQuery] int? employeeId, CancellationToken ct)
    {
        var target = ResolveEmployeeId(employeeId);
        var created = await _leave.ApplyAsync(target, request, ct);

        return CreatedAtAction(nameof(GetHistory), new { employeeId = target }, created);
    }

    /// <summary>Approves or rejects. The domain refuses a decision on one's own request.</summary>
    [HttpPost("requests/{id:int}/decision")]
    [Authorize(Roles = "Admin,HR")]
    [ProducesResponseType(typeof(LeaveRequestResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<LeaveRequestResponse>> Decide(int id, LeaveDecisionRequest request, CancellationToken ct) =>
        Ok(await _leave.DecideAsync(id, request, ct));

    [HttpPost("requests/{id:int}/cancel")]
    [ProducesResponseType(typeof(LeaveRequestResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<LeaveRequestResponse>> Cancel(int id, CancellationToken ct) =>
        Ok(await _leave.CancelAsync(id, ct));

    [HttpGet("requests")]
    [ProducesResponseType(typeof(IReadOnlyList<LeaveRequestResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<LeaveRequestResponse>>> GetHistory(
        [FromQuery] int? employeeId, CancellationToken ct) =>
        Ok(await _leave.GetHistoryAsync(ResolveEmployeeId(employeeId), ct));

    [HttpGet("requests/pending")]
    [Authorize(Roles = "Admin,HR")]
    [ProducesResponseType(typeof(IReadOnlyList<LeaveRequestResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<LeaveRequestResponse>>> GetPending(CancellationToken ct) =>
        Ok(await _leave.GetPendingAsync(ct));

    [HttpGet("balances")]
    [ProducesResponseType(typeof(IReadOnlyList<LeaveBalanceResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<LeaveBalanceResponse>>> GetBalances(
        [FromQuery] int? employeeId, [FromQuery] int? year, CancellationToken ct) =>
        Ok(await _leave.GetBalancesAsync(ResolveEmployeeId(employeeId), year ?? DateTime.UtcNow.Year, ct));
}
