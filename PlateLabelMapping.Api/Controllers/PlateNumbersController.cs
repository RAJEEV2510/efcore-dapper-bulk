using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using PlateLabelMapping.Api.Data;
using PlateLabelMapping.Api.Data.Entities;
using PlateLabelMapping.Api.Dtos;
using PlateLabelMapping.Api.Repositories;

namespace PlateLabelMapping.Api.Controllers;

[ApiController]
[Route("api/plates")]
[Produces("application/json")]
public sealed class PlateNumbersController : ControllerBase
{
    private const int MaxPageSize = 500;

    private readonly IPlateNumberRepository _repo;
    private readonly IBulkMappingRepository _bulk;
    private readonly LazyAppDbContext _lazyDb;
    private readonly BulkLimitsOptions _limits;

    public PlateNumbersController(
        IPlateNumberRepository repo,
        IBulkMappingRepository bulk,
        LazyAppDbContext lazyDb,
        IOptions<BulkLimitsOptions> limits)
    {
        _repo = repo;
        _bulk = bulk;
        _lazyDb = lazyDb;
        _limits = limits.Value;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<PlateNumberResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<PlateNumberResponse>>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var (items, total) = await _repo.ListAsync(page, pageSize, ct);
        return Ok(new PagedResponse<PlateNumberResponse>(
            items.Select(ToResponse).ToList(), page, pageSize, total));
    }

    [HttpGet("{id:long}")]
    [ProducesResponseType(typeof(PlateNumberResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlateNumberResponse>> Get(long id, CancellationToken ct)
    {
        var entity = await _repo.GetAsync(id, ct);
        return entity is null ? NotFound() : Ok(ToResponse(entity));
    }

    // Eager loading: one query (or split queries) pulls plate + labels up front.
    // Cost: pays for the JOIN even when caller doesn't need labels.
    // Benefit: zero extra round-trips.
    [HttpGet("{id:long}/eager")]
    [ProducesResponseType(typeof(PlateNumberWithLabelsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlateNumberWithLabelsResponse>> GetEager(long id, CancellationToken ct)
    {
        var entity = await _repo.GetWithLabelsEagerAsync(id, ct);
        return entity is null ? NotFound() : Ok(ToResponseWithLabels(entity));
    }

    // Explicit loading: plate first, then a deliberate second round-trip for labels.
    // Cost: two round-trips and tracking required.
    // Benefit: caller controls when (and whether) related data is fetched.
    [HttpGet("{id:long}/explicit")]
    [ProducesResponseType(typeof(PlateNumberWithLabelsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlateNumberWithLabelsResponse>> GetExplicit(long id, CancellationToken ct)
    {
        var entity = await _repo.GetWithLabelsExplicitAsync(id, ct);
        return entity is null ? NotFound() : Ok(ToResponseWithLabels(entity));
    }

    // Lazy loading: navigation property is hit by the response mapper, which triggers
    // a SELECT under the covers. Easy to write but the source of N+1 query bugs in lists.
    // This endpoint deliberately uses a separate DbContext registered with proxies enabled.
    [HttpGet("{id:long}/lazy")]
    [ProducesResponseType(typeof(PlateNumberWithLabelsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlateNumberWithLabelsResponse>> GetLazy(long id, CancellationToken ct)
    {
        // No Include, no LoadAsync. The proxy will issue a query when .Labels is enumerated below.
        var entity = await _lazyDb.PlateNumbers.FirstOrDefaultAsync(p => p.Id == id, ct);
        return entity is null ? NotFound() : Ok(ToResponseWithLabels(entity));
    }

    [HttpPost]
    [ProducesResponseType(typeof(PlateNumberResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlateNumberResponse>> Create(
        [FromBody] CreatePlateNumberRequest body, CancellationToken ct)
    {
        try
        {
            var entity = await _repo.CreateAsync(body.Number.Trim(), ct);
            return CreatedAtAction(nameof(Get), new { id = entity.Id }, ToResponse(entity));
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            return Conflict(new { error = $"Plate '{body.Number}' already exists." });
        }
    }

    [HttpPost("bulk")]
    [ProducesResponseType(typeof(BulkCreatePlateNumbersResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BulkCreatePlateNumbersResponse>> BulkCreate(
        [FromBody] BulkCreatePlateNumbersRequest body, CancellationToken ct)
    {
        if (body.Numbers.Count > _limits.MaxBulkPlateInsert)
        {
            return BadRequest(new
            {
                error = $"Too many plate numbers. Max per request is {_limits.MaxBulkPlateInsert}."
            });
        }

        var (inserted, skipped) = await _bulk.BulkInsertPlateNumbersAsync(body.Numbers, ct);
        return Ok(new BulkCreatePlateNumbersResponse(inserted, skipped));
    }

    [HttpPut("{id:long}")]
    [ProducesResponseType(typeof(PlateNumberResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlateNumberResponse>> Update(
        long id, [FromBody] UpdatePlateNumberRequest body, CancellationToken ct)
    {
        try
        {
            var entity = await _repo.UpdateAsync(id, body.Number.Trim(), ct);
            return entity is null ? NotFound() : Ok(ToResponse(entity));
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            return Conflict(new { error = $"Plate '{body.Number}' already exists." });
        }
    }

    [HttpDelete("{id:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        var ok = await _repo.DeleteAsync(id, ct);
        return ok ? NoContent() : NotFound();
    }

    private static PlateNumberResponse ToResponse(PlateNumber p) =>
        new(p.Id, p.Number, p.CreatedAt, p.UpdatedAt);

    private static PlateNumberWithLabelsResponse ToResponseWithLabels(PlateNumber p) =>
        new(
            p.Id,
            p.Number,
            p.CreatedAt,
            p.UpdatedAt,
            p.Labels.Select(l => new LabelResponse(l.Id, l.Name, l.Color, l.CreatedAt)).ToList());
}
