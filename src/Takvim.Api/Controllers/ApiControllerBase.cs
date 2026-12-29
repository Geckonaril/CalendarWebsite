using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Takvim.Api.Controllers;

/// <summary>JWT ile korunan uç noktaların ortak tabanı.</summary>
[ApiController]
[Authorize]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>Oturum açmış kullanıcının kimliği (token'daki "sub" bilgisi).</summary>
    protected int UserId =>
        int.Parse(User.FindFirst(JwtRegisteredClaimNames.Sub)!.Value);
}
