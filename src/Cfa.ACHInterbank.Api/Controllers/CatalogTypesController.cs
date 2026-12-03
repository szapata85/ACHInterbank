using Cfa.ACHInterbank.Application.ACH.Interfaces;
using Cfa.ACHInterbank.Application.ACH.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cfa.ACHInterbank.Api.Controllers;

[ApiController]
[Route("catalog-types")]
[Authorize]
public class CatalogTypesController : ControllerBase
{
    private readonly ICatalogTypesService _service;

    public CatalogTypesController(ICatalogTypesService service)
    {
        _service = service;
    }

    /// <summary>Consulta los tipos de cuenta (activos e inactivos) soportados por ACH Interbank.</summary>
    [HttpGet("account-types")]
    [Authorize(Policy = "CanReadAccountTypes")]
    [ProducesResponseType(typeof(IReadOnlyList<CatalogTypeItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetAccountTypes(CancellationToken ct = default)
        => Ok(await _service.GetAllAsync("account-types", ct));

    /// <summary>Consulta los tipos internos de transacción (activos e inactivos) registrados en el catálogo.</summary>
    [HttpGet("transaction-types")]
    [Authorize(Policy = "CanReadTransactionTypes")]
    [ProducesResponseType(typeof(IReadOnlyList<CatalogTypeItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetTransactionTypes(CancellationToken ct = default)
        => Ok(await _service.GetAllAsync("transaction-types", ct));

    [HttpGet("{catalogType}")]
    [Authorize(Policy = "CanManageAch")]
    public async Task<IActionResult> GetAll(string catalogType, CancellationToken ct = default)
    {
        try
        {
            var items = await _service.GetAllAsync(catalogType, ct);
            return Ok(items);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("{catalogType}")]
    [Authorize(Policy = "CanManageAch")]
    public async Task<IActionResult> Create(string catalogType, [FromBody] CatalogTypeUpsertRequest request, CancellationToken ct = default)
    {
        try
        {
            var created = await _service.CreateAsync(catalogType, request, ct);
            return Ok(created);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (CatalogConflictException ex)
        {
            return Conflict(ex.Message);
        }
    }

    [HttpPut("{catalogType}/{code}")]
    [Authorize(Policy = "CanManageAch")]
    public async Task<IActionResult> Update(string catalogType, string code, [FromBody] CatalogTypeUpsertRequest request, CancellationToken ct = default)
    {
        try
        {
            var updated = await _service.UpdateAsync(catalogType, code, request, ct);
            return Ok(updated);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (CatalogConflictException ex)
        {
            return Conflict(ex.Message);
        }
    }

    /// <summary>Elimina un registro; en account-types y transaction-types aplica baja lógica, conserva el código y sus referencias.</summary>
    [HttpDelete("{catalogType}/{code}")]
    [Authorize(Policy = "CanManageAch")]
    public async Task<IActionResult> Delete(string catalogType, string code, CancellationToken ct = default)
    {
        try
        {
            await _service.DeleteAsync(catalogType, code, ct);
            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (CatalogConflictException ex)
        {
            return Conflict(ex.Message);
        }
    }
}
