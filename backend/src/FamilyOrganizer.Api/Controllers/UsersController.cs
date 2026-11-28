using FamilyOrganizer.Application.Users;
using Microsoft.AspNetCore.Mvc;

namespace FamilyOrganizer.Api.Controllers;

[ApiController]
[Route("api/users")]
public class UsersController(UserService users, AuthService auth) : ControllerBase
{
    /// <summary>Active family members (public info) for anyone who can read family data.</summary>
    [HttpGet("members")]
    public Task<IReadOnlyList<MemberDto>> Members(CancellationToken ct) => auth.ListMembersAsync(ct);

    [HttpGet]
    public Task<IReadOnlyList<UserDto>> List(CancellationToken ct) => users.ListAsync(ct);

    [HttpPost]
    public Task<UserDto> Create(CreateUserRequest request, CancellationToken ct) => users.CreateAsync(request, ct);

    [HttpPut("{id:guid}")]
    public Task<UserDto> Update(Guid id, UpdateUserRequest request, CancellationToken ct) => users.UpdateAsync(id, request, ct);

    [HttpPost("{id:guid}/pin")]
    public async Task<IActionResult> ResetPin(Guid id, ResetPinRequest request, CancellationToken ct)
    {
        await users.ResetPinAsync(id, request.Pin, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/password")]
    public async Task<IActionResult> SetPassword(Guid id, SetPasswordRequest request, CancellationToken ct)
    {
        await users.SetPasswordAsync(id, request.Password, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/unlock")]
    public async Task<IActionResult> Unlock(Guid id, CancellationToken ct)
    {
        await users.UnlockAsync(id, ct);
        return NoContent();
    }
}
