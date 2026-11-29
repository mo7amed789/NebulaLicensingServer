using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NebulaLicensingServer.Common;
using NebulaLicensingServer.Constants;
using NebulaLicensingServer.DTOs.AuditLogs.Requests;
using NebulaLicensingServer.DTOs.AuditLogs.Responses;
using NebulaLicensingServer.DTOs.Licenses.Responses;
using NebulaLicensingServer.Interfaces;

namespace NebulaLicensingServer.Controllers;

/// <summary>
/// JSON view of the audit trail for the desktop admin console. The Razor
/// dashboard keeps its cookie-authenticated view; this exposes the same search
/// to JWT clients.
/// </summary>
[ApiController]
[Route("api/audit")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = Roles.Administrator)]
[Produces("application/json")]
public sealed class AuditApiController(IAuditLogService auditLogService) : ControllerBase
{
    private readonly IAuditLogService _auditLogService = auditLogService;

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<AuditLogResponse>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<AuditLogResponse>>), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ApiResponse<PagedResult<AuditLogResponse>>>> Search(
        [FromQuery] AuditLogSearchRequest request, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, request.Page);
        var size = Math.Clamp(request.PageSize, 1, 200);
        var result = await _auditLogService.SearchAsync(new AuditLogSearchRequest
        {
            User = request.User,
            Action = request.Action,
            License = request.License,
            IpAddress = request.IpAddress,
            From = request.From,
            To = request.To,
            Page = page,
            PageSize = size,
        }, cancellationToken);

        if (result.IsFailure || result.Value is null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError,
                ApiResponse<PagedResult<AuditLogResponse>>.Fail(
                    result.Error ?? "Unexpected server error.", result.ErrorCode));
        }

        return Ok(ApiResponse<PagedResult<AuditLogResponse>>.Ok(result.Value));
    }
}
