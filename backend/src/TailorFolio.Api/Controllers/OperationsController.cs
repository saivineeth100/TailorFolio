using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TailorFolio.Application.Operations;

namespace TailorFolio.Api.Controllers;

[ApiController]
[Authorize(Policy = "OwnerSession", Roles = "User")]
public sealed class OperationsController(IOperations operations) : ControllerBase
{
    private const string Client = "web";
    private const string Defaults = "/v1/workspaces/{workspace:guid}/print-defaults";
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet("/v1/operations/{id:guid}")]
    public async Task<ActionResult<Receipt>> Recover(Guid id, CancellationToken token) =>
        await operations.RecoverAsync(Actor, Client, id, token) is { } receipt ? Ok(receipt) : Error("NOT_FOUND");

    [HttpGet(Defaults)]
    public async Task<ActionResult<Settings>> Read(Guid workspace, CancellationToken token) =>
        await operations.ReadAsync(new(Actor, workspace, Client), token) is { } value ? Ok(value) : Error("NOT_FOUND");

    [HttpPost(Defaults)]
    public async Task<ActionResult<Receipt>> Execute(Guid workspace, Batch batch, CancellationToken token)
    {
        var outcome = await operations.ExecuteAsync(new(Actor, workspace, Client), batch, token);
        return outcome.Error is { } error ? Error(error) : Ok(outcome.Result);
    }

    private ObjectResult Error(string code) => Problem(statusCode: code switch
    {
        "NOT_FOUND" => 404,
        "KEY_REUSED" => 409,
        "VERSION_MISMATCH" => 412,
        "VERSION_REQUIRED" => 428,
        "INVALID_CHANGE" => 422,
        _ => 500
    }, extensions: new Dictionary<string, object?> { ["code"] = code });
}
