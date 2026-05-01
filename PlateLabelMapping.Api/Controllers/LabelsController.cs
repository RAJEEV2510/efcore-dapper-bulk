using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PlateLabelMapping.Api.Data.Entities;
using PlateLabelMapping.Api.Dtos;
using PlateLabelMapping.Api.Repositories;

namespace PlateLabelMapping.Api.Controllers;

[ApiController]
[Route("api/labels")]
[Produces("application/json")]
public sealed class LabelsController : ControllerBase
{
    private readonly ILabelRepository _repo;

    public LabelsController(ILabelRepository repo) => _repo = repo;

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<LabelResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<LabelResponse>>> List(CancellationToken ct)
    {
        var items = await _repo.ListAsync(ct);
        return Ok(items.Select(ToResponse).ToList());
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(LabelResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<LabelResponse>> Get(int id, CancellationToken ct)
    {
        var entity = await _repo.GetAsync(id, ct);
        return entity is null ? NotFound() : Ok(ToResponse(entity));
    }

    [HttpPost]
    [ProducesResponseType(typeof(LabelResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<LabelResponse>> Create(
        [FromBody] CreateLabelRequest body, CancellationToken ct)
    {
        try
        {
            var entity = await _repo.CreateAsync(body.Name.Trim(), body.Color, ct);
            return CreatedAtAction(nameof(Get), new { id = entity.Id }, ToResponse(entity));
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            return Conflict(new { error = $"Label '{body.Name}' already exists." });
        }
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(LabelResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<LabelResponse>> Update(
        int id, [FromBody] UpdateLabelRequest body, CancellationToken ct)
    {
        try
        {
            var entity = await _repo.UpdateAsync(id, body.Name.Trim(), body.Color, ct);
            return entity is null ? NotFound() : Ok(ToResponse(entity));
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            return Conflict(new { error = $"Label '{body.Name}' already exists." });
        }
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var ok = await _repo.DeleteAsync(id, ct);
        return ok ? NoContent() : NotFound();
    }

    private static LabelResponse ToResponse(Label l) =>
        new(l.Id, l.Name, l.Color, l.CreatedAt);
}
