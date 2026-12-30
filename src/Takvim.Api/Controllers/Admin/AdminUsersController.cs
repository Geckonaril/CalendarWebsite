using Microsoft.AspNetCore.Mvc;
using Takvim.Api.Contracts;
using Takvim.Api.Services;

namespace Takvim.Api.Controllers.Admin;

/// <summary>Kullanıcı yönetimi. Yalnızca yöneticiler erişebilir.</summary>
[Route("api/admin")]
public class AdminUsersController : AdminControllerBase
{
    private readonly AdminUserService _users;
    private readonly AccountService _accounts;

    public AdminUsersController(AdminUserService users, AccountService accounts)
    {
        _users = users;
        _accounts = accounts;
    }

    /// <summary>Kullanıcı ve içerik sayılarının özeti.</summary>
    [HttpGet("stats")]
    public async Task<ActionResult<AdminStatsResponse>> GetStats(CancellationToken ct) =>
        await _users.GetStatsAsync(ct);

    /// <summary>Kullanıcıları arar, filtreler ve sayfalar.</summary>
    [HttpGet("users")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResponse<AdminUserResponse>>> GetAll(
        [FromQuery] AdminUserQuery query, CancellationToken ct) =>
        await _users.ListAsync(query, ct);

    /// <summary>Tek bir kullanıcının bilgileri.</summary>
    [HttpGet("users/{id:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminUserResponse>> GetById(
        int id, CancellationToken ct) =>
        await _users.GetAsync(id, ct);

    /// <summary>
    /// Kullanıcıyı yönetici yapar veya yetkisini alır. Değişiklik açık
    /// oturumlarda hemen geçerlidir.
    /// </summary>
    [HttpPut("users/{id:int}/role")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminUserResponse>> SetRole(
        int id, UserRoleRequest request, CancellationToken ct) =>
        await _users.SetRoleAsync(UserId, id, request.Role!.Value, ct);

    /// <summary>
    /// Hesabı askıya alır veya yeniden açar. Askıdaki kullanıcının açık
    /// oturumu hemen kapanır, verileri silinmez.
    /// </summary>
    [HttpPut("users/{id:int}/status")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminUserResponse>> SetStatus(
        int id, UserStatusRequest request, CancellationToken ct) =>
        await _users.SetActiveAsync(UserId, id, request.IsActive!.Value, ct);

    /// <summary>
    /// Parolasını unutan kullanıcı için bir saat geçerli, tek kullanımlık kod
    /// üretir. Yeni parolayı kullanıcı kendisi belirler.
    /// </summary>
    [HttpPost("users/{id:int}/password-reset")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PasswordResetResponse>> CreatePasswordReset(int id) =>
        await _accounts.CreatePasswordResetAsync(UserId, id);

    /// <summary>Hesabı bütün takvim, etkinlik ve kategorileriyle kalıcı olarak siler.</summary>
    [HttpDelete("users/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await _users.DeleteAsync(UserId, id, ct);
        return NoContent();
    }
}
