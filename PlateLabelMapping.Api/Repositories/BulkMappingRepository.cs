using Dapper;
using Npgsql;
using NpgsqlTypes;
using PlateLabelMapping.Api.Data.Entities;
using PlateLabelMapping.Api.Dtos;

namespace PlateLabelMapping.Api.Repositories;

public sealed class BulkMappingRepository : IBulkMappingRepository
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<BulkMappingRepository> _logger;

    public BulkMappingRepository(NpgsqlDataSource dataSource, ILogger<BulkMappingRepository> logger)
    {
        _dataSource = dataSource;
        _logger = logger;
    }

    // COPY FROM STDIN BINARY into a temp table, then INSERT ... ON CONFLICT DO NOTHING
    // into the real table. This is the fastest path on Postgres for tens of thousands of rows
    // and stays idempotent (re-uploading existing numbers returns Skipped > 0).
    public async Task<(int Inserted, int Skipped)> BulkInsertPlateNumbersAsync(
        IReadOnlyList<string> numbers, CancellationToken ct)
    {
        if (numbers.Count == 0) return (0, 0);

        var distinct = numbers
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await using (var cmd = new NpgsqlCommand(
            "CREATE TEMP TABLE _stage_plate_numbers (number TEXT NOT NULL) ON COMMIT DROP;", conn, tx))
        {
            await cmd.ExecuteNonQueryAsync(ct);
        }

        await using (var importer = await conn.BeginBinaryImportAsync(
            "COPY _stage_plate_numbers (number) FROM STDIN (FORMAT BINARY)", ct))
        {
            foreach (var n in distinct)
            {
                await importer.StartRowAsync(ct);
                await importer.WriteAsync(n, NpgsqlDbType.Text, ct);
            }
            await importer.CompleteAsync(ct);
        }

        const string mergeSql = @"
            INSERT INTO plate_numbers (number)
            SELECT s.number FROM _stage_plate_numbers s
            ON CONFLICT (number) DO NOTHING;";

        int inserted;
        await using (var cmd = new NpgsqlCommand(mergeSql, conn, tx))
        {
            inserted = await cmd.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);
        var skipped = distinct.Count - inserted;
        _logger.LogInformation(
            "Bulk insert plates: requested={Requested} distinct={Distinct} inserted={Inserted} skipped={Skipped}",
            numbers.Count, distinct.Count, inserted, skipped);
        return (inserted, skipped);
    }

    // Single round-trip. UNNEST expands the array param into rows, INSERT ... ON CONFLICT
    // makes it idempotent. No entity hydration, no change tracker, no N+1.
    public async Task<int> AttachLabelToPlatesAsync(
        int labelId, IReadOnlyList<long> plateIds, string? assignedBy, CancellationToken ct)
    {
        if (plateIds.Count == 0) return 0;
        var ids = plateIds.Distinct().ToArray();

        const string sql = @"
            INSERT INTO plate_number_labels (plate_number_id, label_id, assigned_at, assigned_by)
            SELECT pid, @LabelId, NOW(), @AssignedBy
            FROM UNNEST(@PlateIds) AS pid
            ON CONFLICT (plate_number_id, label_id) DO NOTHING;";

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync(new CommandDefinition(
            sql,
            new { LabelId = labelId, PlateIds = ids, AssignedBy = assignedBy },
            cancellationToken: ct));
    }

    public async Task<int> DetachLabelFromPlatesAsync(
        int labelId, IReadOnlyList<long> plateIds, CancellationToken ct)
    {
        if (plateIds.Count == 0) return 0;
        var ids = plateIds.Distinct().ToArray();

        const string sql = @"
            DELETE FROM plate_number_labels
            WHERE label_id = @LabelId
              AND plate_number_id = ANY(@PlateIds);";

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync(new CommandDefinition(
            sql,
            new { LabelId = labelId, PlateIds = ids },
            cancellationToken: ct));
    }

    public async Task<int> AttachLabelsToPlateAsync(
        long plateId, IReadOnlyList<int> labelIds, string? assignedBy, CancellationToken ct)
    {
        if (labelIds.Count == 0) return 0;
        var ids = labelIds.Distinct().ToArray();

        const string sql = @"
            INSERT INTO plate_number_labels (plate_number_id, label_id, assigned_at, assigned_by)
            SELECT @PlateId, lid, NOW(), @AssignedBy
            FROM UNNEST(@LabelIds) AS lid
            ON CONFLICT (plate_number_id, label_id) DO NOTHING;";

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync(new CommandDefinition(
            sql,
            new { PlateId = plateId, LabelIds = ids, AssignedBy = assignedBy },
            cancellationToken: ct));
    }

    public async Task<int> DetachLabelsFromPlateAsync(
        long plateId, IReadOnlyList<int> labelIds, CancellationToken ct)
    {
        if (labelIds.Count == 0) return 0;
        var ids = labelIds.Distinct().ToArray();

        const string sql = @"
            DELETE FROM plate_number_labels
            WHERE plate_number_id = @PlateId
              AND label_id = ANY(@LabelIds);";

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync(new CommandDefinition(
            sql,
            new { PlateId = plateId, LabelIds = ids },
            cancellationToken: ct));
    }

    // Apply many arbitrary (plateId, labelId) pairs in one round-trip via UNNEST of two
    // parallel arrays. This is the canonical bulk write the user asked about.
    public async Task<int> ApplyPairsAsync(
        IReadOnlyList<MappingPair> pairs, string? assignedBy, CancellationToken ct)
    {
        if (pairs.Count == 0) return 0;

        var distinct = pairs
            .GroupBy(p => (p.PlateId, p.LabelId))
            .Select(g => g.Key)
            .ToArray();

        var plateIds = new long[distinct.Length];
        var labelIds = new int[distinct.Length];
        for (var i = 0; i < distinct.Length; i++)
        {
            plateIds[i] = distinct[i].PlateId;
            labelIds[i] = distinct[i].LabelId;
        }

        const string sql = @"
            INSERT INTO plate_number_labels (plate_number_id, label_id, assigned_at, assigned_by)
            SELECT p, l, NOW(), @AssignedBy
            FROM UNNEST(@PlateIds, @LabelIds) AS t(p, l)
            ON CONFLICT (plate_number_id, label_id) DO NOTHING;";

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync(new CommandDefinition(
            sql,
            new { PlateIds = plateIds, LabelIds = labelIds, AssignedBy = assignedBy },
            cancellationToken: ct));
    }

    public async Task<int> DetachLabelFromAllPlatesAsync(int labelId, CancellationToken ct)
    {
        const string sql = "DELETE FROM plate_number_labels WHERE label_id = @LabelId;";
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync(new CommandDefinition(
            sql, new { LabelId = labelId }, cancellationToken: ct));
    }

    // The 60k-plates-with-one-label case. Single transaction:
    //   1. COPY incoming numbers into a temp table.
    //   2. INSERT … ON CONFLICT DO NOTHING into plate_numbers (idempotent on existing numbers).
    //   3. INSERT mappings for ALL plates that match the staged numbers, including pre-existing
    //      ones, so the label gets applied uniformly. ON CONFLICT keeps it idempotent on
    //      already-labeled plates too.
    public async Task<BulkCreatePlatesWithLabelResponse> BulkInsertPlatesWithLabelAsync(
        int labelId, IReadOnlyList<string> numbers, string? assignedBy, CancellationToken ct)
    {
        if (numbers.Count == 0) return new BulkCreatePlatesWithLabelResponse(0, 0, 0, 0);

        var distinct = numbers
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await using (var cmd = new NpgsqlCommand(
            "CREATE TEMP TABLE _stage_plates_with_label (number TEXT NOT NULL) ON COMMIT DROP;", conn, tx))
        {
            await cmd.ExecuteNonQueryAsync(ct);
        }

        await using (var importer = await conn.BeginBinaryImportAsync(
            "COPY _stage_plates_with_label (number) FROM STDIN (FORMAT BINARY)", ct))
        {
            foreach (var n in distinct)
            {
                await importer.StartRowAsync(ct);
                await importer.WriteAsync(n, NpgsqlDbType.Text, ct);
            }
            await importer.CompleteAsync(ct);
        }

        const string upsertPlatesSql = @"
            INSERT INTO plate_numbers (number)
            SELECT s.number FROM _stage_plates_with_label s
            ON CONFLICT (number) DO NOTHING;";

        int platesInserted;
        await using (var cmd = new NpgsqlCommand(upsertPlatesSql, conn, tx))
        {
            platesInserted = await cmd.ExecuteNonQueryAsync(ct);
        }

        const string attachSql = @"
            INSERT INTO plate_number_labels (plate_number_id, label_id, assigned_at, assigned_by)
            SELECT p.id, @LabelId, NOW(), @AssignedBy
            FROM plate_numbers p
            JOIN _stage_plates_with_label s ON s.number = p.number
            ON CONFLICT (plate_number_id, label_id) DO NOTHING;";

        int mappingsInserted;
        await using (var cmd = new NpgsqlCommand(attachSql, conn, tx))
        {
            cmd.Parameters.AddWithValue("@LabelId", labelId);
            cmd.Parameters.AddWithValue("@AssignedBy", (object?)assignedBy ?? DBNull.Value);
            mappingsInserted = await cmd.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);

        var platesSkipped = distinct.Count - platesInserted;
        var mappingsSkipped = distinct.Count - mappingsInserted;

        _logger.LogInformation(
            "Bulk plates+label: labelId={LabelId} requested={Requested} distinct={Distinct} platesInserted={PI} platesSkipped={PS} mappingsInserted={MI} mappingsSkipped={MS}",
            labelId, numbers.Count, distinct.Count, platesInserted, platesSkipped, mappingsInserted, mappingsSkipped);

        return new BulkCreatePlatesWithLabelResponse(
            platesInserted, platesSkipped, mappingsInserted, mappingsSkipped);
    }

    // Replace the label set on a plate. One CTE-based statement: DELETE labels not in the
    // target set, INSERT the new ones. Atomic, single round-trip, returns precise add/remove
    // counts. Empty labelIds = remove all labels for the plate (valid sync semantics).
    public async Task<MappingSyncResponse> SetLabelsForPlateAsync(
        long plateId, IReadOnlyList<int> labelIds, string? assignedBy, CancellationToken ct)
    {
        var ids = labelIds.Distinct().ToArray();

        const string sql = @"
            WITH deleted AS (
                DELETE FROM plate_number_labels
                WHERE plate_number_id = @PlateId
                  AND label_id <> ALL(@LabelIds)
                RETURNING 1
            ),
            inserted AS (
                INSERT INTO plate_number_labels (plate_number_id, label_id, assigned_at, assigned_by)
                SELECT @PlateId, lid, NOW(), @AssignedBy
                FROM UNNEST(@LabelIds) AS lid
                ON CONFLICT (plate_number_id, label_id) DO NOTHING
                RETURNING 1
            )
            SELECT
                (SELECT COUNT(*) FROM inserted)::int AS Added,
                (SELECT COUNT(*) FROM deleted)::int  AS Removed;";

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleAsync<MappingSyncResponse>(new CommandDefinition(
            sql,
            new { PlateId = plateId, LabelIds = ids, AssignedBy = assignedBy },
            cancellationToken: ct));
    }

    // Symmetric to SetLabelsForPlateAsync — replaces the plate set on a label.
    public async Task<MappingSyncResponse> SetPlatesForLabelAsync(
        int labelId, IReadOnlyList<long> plateIds, string? assignedBy, CancellationToken ct)
    {
        var ids = plateIds.Distinct().ToArray();

        const string sql = @"
            WITH deleted AS (
                DELETE FROM plate_number_labels
                WHERE label_id = @LabelId
                  AND plate_number_id <> ALL(@PlateIds)
                RETURNING 1
            ),
            inserted AS (
                INSERT INTO plate_number_labels (plate_number_id, label_id, assigned_at, assigned_by)
                SELECT pid, @LabelId, NOW(), @AssignedBy
                FROM UNNEST(@PlateIds) AS pid
                ON CONFLICT (plate_number_id, label_id) DO NOTHING
                RETURNING 1
            )
            SELECT
                (SELECT COUNT(*) FROM inserted)::int AS Added,
                (SELECT COUNT(*) FROM deleted)::int  AS Removed;";

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleAsync<MappingSyncResponse>(new CommandDefinition(
            sql,
            new { LabelId = labelId, PlateIds = ids, AssignedBy = assignedBy },
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<Label>> GetLabelsForPlateAsync(long plateId, CancellationToken ct)
    {
        const string sql = @"
            SELECT l.id AS Id, l.name AS Name, l.color AS Color, l.created_at AS CreatedAt
            FROM labels l
            JOIN plate_number_labels pnl ON pnl.label_id = l.id
            WHERE pnl.plate_number_id = @PlateId
            ORDER BY l.id;";

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<Label>(new CommandDefinition(
            sql, new { PlateId = plateId }, cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<(IReadOnlyList<PlateNumber> Items, long Total)> GetPlatesForLabelAsync(
        int labelId, int page, int pageSize, CancellationToken ct)
    {
        const string countSql =
            "SELECT COUNT(*) FROM plate_number_labels WHERE label_id = @LabelId;";

        const string pageSql = @"
            SELECT p.id AS Id, p.number AS Number, p.created_at AS CreatedAt, p.updated_at AS UpdatedAt
            FROM plate_numbers p
            JOIN plate_number_labels pnl ON pnl.plate_number_id = p.id
            WHERE pnl.label_id = @LabelId
            ORDER BY p.id
            OFFSET @Offset
            LIMIT @Limit;";

        await using var conn = await _dataSource.OpenConnectionAsync(ct);

        var total = await conn.ExecuteScalarAsync<long>(new CommandDefinition(
            countSql, new { LabelId = labelId }, cancellationToken: ct));

        var rows = await conn.QueryAsync<PlateNumber>(new CommandDefinition(
            pageSql,
            new { LabelId = labelId, Offset = (page - 1) * pageSize, Limit = pageSize },
            cancellationToken: ct));

        return (rows.ToList(), total);
    }
}
