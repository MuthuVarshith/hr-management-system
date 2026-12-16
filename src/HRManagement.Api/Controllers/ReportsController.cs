using HRManagement.Application.DTOs;
using HRManagement.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRManagement.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Roles = "Admin,HR")]
[Produces("application/json")]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reports;

    public ReportsController(IReportService reports) => _reports = reports;

    [HttpGet("employees")]
    [ProducesResponseType(typeof(EmployeeStatisticsResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<EmployeeStatisticsResponse>> EmployeeStatistics(CancellationToken ct) =>
        Ok(await _reports.GetEmployeeStatisticsAsync(ct));

    [HttpGet("departments/{id:int}")]
    [ProducesResponseType(typeof(DepartmentReportResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DepartmentReportResponse>> DepartmentReport(int id, CancellationToken ct) =>
        Ok(await _reports.GetDepartmentReportAsync(id, ct));

    [HttpGet("attendance")]
    [ProducesResponseType(typeof(AttendanceSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AttendanceSummaryResponse>> AttendanceSummary(
        [FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) =>
        Ok(await _reports.GetAttendanceSummaryAsync(from, to, ct));

    [HttpGet("leave")]
    [ProducesResponseType(typeof(LeaveReportResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<LeaveReportResponse>> LeaveReport(
        [FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) =>
        Ok(await _reports.GetLeaveReportAsync(from, to, ct));
}
