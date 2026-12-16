using HRManagement.Application.DTOs;
using HRManagement.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRManagement.Api.Controllers;

[ApiController]
[Route("api/attendance")]
[Authorize]
[Produces("application/json")]
public class AttendanceController : HrControllerBase
{
    private readonly IAttendanceService _attendance;

    public AttendanceController(IAttendanceService attendance, ICurrentUser currentUser) : base(currentUser) =>
        _attendance = attendance;

    /// <summary>Records arrival for today. A second call in the same day is a 409.</summary>
    [HttpPost("check-in")]
    [ProducesResponseType(typeof(AttendanceResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AttendanceResponse>> CheckIn([FromQuery] int? employeeId, CancellationToken ct)
    {
        var response = await _attendance.CheckInAsync(ResolveEmployeeId(employeeId), ct);
        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpPost("check-out")]
    [ProducesResponseType(typeof(AttendanceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AttendanceResponse>> CheckOut([FromQuery] int? employeeId, CancellationToken ct) =>
        Ok(await _attendance.CheckOutAsync(ResolveEmployeeId(employeeId), ct));

    [HttpGet("records")]
    [ProducesResponseType(typeof(IReadOnlyList<AttendanceResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AttendanceResponse>>> GetRecords(
        [FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] int? employeeId, CancellationToken ct) =>
        Ok(await _attendance.GetForEmployeeAsync(ResolveEmployeeId(employeeId), from, to, ct));

    /// <summary>Monthly summary, counting approved leave separately from absence.</summary>
    [HttpGet("reports/monthly")]
    [ProducesResponseType(typeof(MonthlyAttendanceReport), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<MonthlyAttendanceReport>> GetMonthly(
        [FromQuery] int year, [FromQuery] int month, [FromQuery] int? employeeId, CancellationToken ct) =>
        Ok(await _attendance.GetMonthlyReportAsync(ResolveEmployeeId(employeeId), year, month, ct));
}
