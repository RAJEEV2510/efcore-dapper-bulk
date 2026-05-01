using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PlateLabelMapping.Api.Data.Entities;
using PlateLabelMapping.Api.Dtos;
using PlateLabelMapping.Api.Repositories;

namespace PlateLabelMapping.Api.Controllers;

[ApiController]
[Produces("application/json")]
public sealed class PlateNumberLabelsController : ControllerBase
{
    private const int MaxPageSize = 500;

    private readonly IBulkMappingRepository _bulk;
    private readonly BulkLimitsOptions _limits;

    public PlateNumberLabelsController(
        IBulkMappingRepository bulk,
        IOptions<BulkLimitsOptions> limits)
    {
        _bulk = bulk;
        _limits = limits.Value;
    }

    // Attach one label to many plates — the canonical bulk path.
    // Single round-trip via UNNEST + ON CONFLICT DO NOTHING (idempotent).
    [HttpPost("api/labels/{labelId:int}/plates")]
    [ProducesResponseType(typeof(MappingMutationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MappingMutationResponse>> AttachLabelToPlates(
        int labelId,
        [FromBody] AttachLabelToPlatesRequest body,
        CancellationToken ct)
    {
        if (body.PlateIds.Count > _limits.MaxPlateIdsPerRequest)
        {
            return BadRequest(new
            {
                error = $"Too many plate ids. Max per request is {_limits.MaxPlateIdsPerRequest}."
            });
        }

        var affected = await _bulk.AttachLabelToPlatesAsync(labelId, body.PlateIds, body.AssignedBy, ct);
        return Ok(new MappingMutationResponse(affected));
    }

    [HttpDelete("api/labels/{labelId:int}/plates")]
    [ProducesResponseType(typeof(MappingMutationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MappingMutationResponse>> DetachLabelFromPlates(
        int labelId,
        [FromBody] DetachLabelFromPlatesRequest body,
        CancellationToken ct)
    {
        if (body.PlateIds.Count > _limits.MaxPlateIdsPerRequest)
        {
            return BadRequest(new
            {
                error = $"Too many plate ids. Max per request is {_limits.MaxPlateIdsPerRequest}."
            });
        }

        var affected = await _bulk.DetachLabelFromPlatesAsync(labelId, body.PlateIds, ct);
        return Ok(new MappingMutationResponse(affected));
    }

    // Detach a label from every plate it's assigned to. Single DELETE statement.
    [HttpDelete("api/labels/{labelId:int}/plates/all")]
    [ProducesResponseType(typeof(MappingMutationResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<MappingMutationResponse>> DetachLabelFromAll(
        int labelId, CancellationToken ct)
    {
        var affected = await _bulk.DetachLabelFromAllPlatesAsync(labelId, ct);
        return Ok(new MappingMutationResponse(affected));
    }

    [HttpGet("api/labels/{labelId:int}/plates")]
    [ProducesResponseType(typeof(PagedResponse<PlateNumberResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<PlateNumberResponse>>> GetPlatesForLabel(
        int labelId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var (items, total) = await _bulk.GetPlatesForLabelAsync(labelId, page, pageSize, ct);
        return Ok(new PagedResponse<PlateNumberResponse>(
            items.Select(p => new PlateNumberResponse(p.Id, p.Number, p.CreatedAt, p.UpdatedAt)).ToList(),
            page, pageSize, total));
    }

    [HttpPost("api/plates/{plateId:long}/labels")]
    [ProducesResponseType(typeof(MappingMutationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MappingMutationResponse>> AttachLabelsToPlate(
        long plateId,
        [FromBody] AttachLabelsToPlateRequest body,
        CancellationToken ct)
    {
        if (body.LabelIds.Count > _limits.MaxLabelIdsPerRequest)
        {
            return BadRequest(new
            {
                error = $"Too many label ids. Max per request is {_limits.MaxLabelIdsPerRequest}."
            });
        }

        var affected = await _bulk.AttachLabelsToPlateAsync(plateId, body.LabelIds, body.AssignedBy, ct);
        return Ok(new MappingMutationResponse(affected));
    }

    [HttpDelete("api/plates/{plateId:long}/labels")]
    [ProducesResponseType(typeof(MappingMutationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MappingMutationResponse>> DetachLabelsFromPlate(
        long plateId,
        [FromBody] DetachLabelsFromPlateRequest body,
        CancellationToken ct)
    {
        if (body.LabelIds.Count > _limits.MaxLabelIdsPerRequest)
        {
            return BadRequest(new
            {
                error = $"Too many label ids. Max per request is {_limits.MaxLabelIdsPerRequest}."
            });
        }

        var affected = await _bulk.DetachLabelsFromPlateAsync(plateId, body.LabelIds, ct);
        return Ok(new MappingMutationResponse(affected));
    }

    [HttpGet("api/plates/{plateId:long}/labels")]
    [ProducesResponseType(typeof(IReadOnlyList<LabelResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<LabelResponse>>> GetLabelsForPlate(
        long plateId, CancellationToken ct)
    {
        var rows = await _bulk.GetLabelsForPlateAsync(plateId, ct);
        return Ok(rows.Select(l => new LabelResponse(l.Id, l.Name, l.Color, l.CreatedAt)).ToList());
    }

    // Apply many arbitrary (plate, label) pairs in one round-trip via UNNEST(arr1, arr2).
    [HttpPost("api/mappings/bulk")]
    [ProducesResponseType(typeof(MappingMutationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MappingMutationResponse>> ApplyPairs(
        [FromBody] BulkMappingRequest body, CancellationToken ct)
    {
        if (body.Pairs.Count > _limits.MaxBulkPairsPerRequest)
        {
            return BadRequest(new
            {
                error = $"Too many pairs. Max per request is {_limits.MaxBulkPairsPerRequest}."
            });
        }

        var affected = await _bulk.ApplyPairsAsync(body.Pairs, body.AssignedBy, ct);
        return Ok(new MappingMutationResponse(affected));
    }

    // Bulk-create plates and attach them to one label, atomically.
    // Use case: "60,000 plate numbers all get tagged 'suspicious'" — pre-existing plates
    // are reused, new ones are created, and the label is attached to every one of them.
    // Idempotent: re-issuing the same request is a no-op.
    [HttpPost("api/labels/{labelId:int}/plates/bulk-create")]
    [ProducesResponseType(typeof(BulkCreatePlatesWithLabelResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BulkCreatePlatesWithLabelResponse>> BulkCreatePlatesWithLabel(
        int labelId,
        [FromBody] BulkCreatePlatesWithLabelRequest body,
        CancellationToken ct)
    {
        if (body.Numbers.Count > _limits.MaxBulkPlateInsert)
        {
            return BadRequest(new
            {
                error = $"Too many plate numbers. Max per request is {_limits.MaxBulkPlateInsert}."
            });
        }

        var result = await _bulk.BulkInsertPlatesWithLabelAsync(
            labelId, body.Numbers, body.AssignedBy, ct);
        return Ok(result);
    }

    // Sync labels on a plate: set the label set to exactly this list. Anything not in the
    // payload is removed; anything new is added; existing assignments stay. Empty list is
    // valid and means "remove all labels from this plate".
    [HttpPut("api/plates/{plateId:long}/labels")]
    [ProducesResponseType(typeof(MappingSyncResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MappingSyncResponse>> SetLabelsForPlate(
        long plateId,
        [FromBody] SetLabelsForPlateRequest body,
        CancellationToken ct)
    {
        if (body.LabelIds.Count > _limits.MaxLabelIdsPerRequest)
        {
            return BadRequest(new
            {
                error = $"Too many label ids. Max per request is {_limits.MaxLabelIdsPerRequest}."
            });
        }

        var result = await _bulk.SetLabelsForPlateAsync(plateId, body.LabelIds, body.AssignedBy, ct);
        return Ok(result);
    }

    // Sync plates on a label: this label should be on exactly these plates. Removes the label
    // from any plate not in the list; adds it to any plate in the list that doesn't have it.
    // Empty list is valid and means "remove this label from every plate".
    [HttpPut("api/labels/{labelId:int}/plates")]
    [ProducesResponseType(typeof(MappingSyncResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MappingSyncResponse>> SetPlatesForLabel(
        int labelId,
        [FromBody] SetPlatesForLabelRequest body,
        CancellationToken ct)
    {
        if (body.PlateIds.Count > _limits.MaxPlateIdsPerRequest)
        {
            return BadRequest(new
            {
                error = $"Too many plate ids. Max per request is {_limits.MaxPlateIdsPerRequest}."
            });
        }

        var result = await _bulk.SetPlatesForLabelAsync(labelId, body.PlateIds, body.AssignedBy, ct);
        return Ok(result);
    }
}
