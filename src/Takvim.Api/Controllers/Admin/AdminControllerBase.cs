using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Takvim.Api.Models;

namespace Takvim.Api.Controllers.Admin;

/// <summary>
/// Yönetici uç noktalarının ortak tabanı. Rol denetimi burada olduğu için
/// yeni eklenen bir yönetici adresinde unutulamaz.
/// </summary>
[Authorize(Roles = Roles.Admin)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public abstract class AdminControllerBase : ApiControllerBase;
