using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace SageNet.Api.Controllers;

[Authorize]
[Route("api/sagestack")]
public sealed class SageStackController(DataContext db) : BaseController
{
    private string Player => User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
    public record GameInput(Guid Id, string Name, int Seats, string Format = "Free", string Notes = "");
    public record GameRow(Guid Id, string Name, int Seats, int Occupied, bool Joined, bool Host, bool Started, string Format, string Notes);
    public record DeckInput(string Name, string Cards, int Revision);
    public record DeckRow(Guid Id, string Name, string Cards, int Revision);

    [HttpGet("games")]
    public async Task<IActionResult> Games(CancellationToken ct)
    {
        if (string.IsNullOrEmpty(Player)) return Unauthorized();
        return Ok(await db.Database.SqlQuery<GameRow>($"""
            SELECT id AS "Id", name AS "Name", seats AS "Seats", cardinality(players) AS "Occupied",
                {Player} = ANY(players) AS "Joined", host = {Player} AS "Host", started AS "Started",
                format AS "Format", notes AS "Notes"
            FROM sagestack.games
            WHERE (host_expires_at IS NULL OR host_expires_at > now())
              AND ({Player} = ANY(players) OR (NOT started AND cardinality(players) < seats))
            ORDER BY created_at DESC
            """).ToListAsync(ct));
    }

    [HttpPost("games")]
    public async Task<IActionResult> Create(GameInput game, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(Player)) return Unauthorized();
        if (game.Id == Guid.Empty || string.IsNullOrWhiteSpace(game.Name) || game.Name.Length > 100 || game.Seats < 1 ||
            game.Format is not ("Standard" or "Commander" or "Brawl" or "Free") || game.Notes?.Length > 500)
            return BadRequest();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO sagestack.games (id, name, seats, host, players, format, notes, host_expires_at)
            VALUES ({game.Id}, {game.Name.Trim()}, {game.Seats}, {Player}, ARRAY[{Player}]::text[], {game.Format}, {game.Notes?.Trim() ?? ""}, now() + interval '2 minutes')
            ON CONFLICT (id) DO NOTHING
            """, ct);
        return NoContent();
    }

    [HttpPost("games/{id:guid}/join")]
    public async Task<IActionResult> Join(Guid id, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(Player)) return Unauthorized();
        var changed = await db.Database.ExecuteSqlAsync($"""
            UPDATE sagestack.games SET players = array_append(players, {Player})
            WHERE id = {id} AND (host_expires_at IS NULL OR host_expires_at > now())
                AND NOT started AND cardinality(players) < seats AND NOT ({Player} = ANY(players))
            """, ct);
        return changed == 1 ? NoContent() : Conflict();
    }

    [HttpPost("games/{id:guid}/start")]
    public async Task<IActionResult> Start(Guid id, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(Player)) return Unauthorized();
        var changed = await db.Database.ExecuteSqlAsync($"""
            UPDATE sagestack.games SET started = true
            WHERE id = {id} AND host = {Player} AND NOT started AND cardinality(players) >= 2
            """, ct);
        return changed == 1 ? NoContent() : Conflict();
    }

    public record RoomRow(string Name, int Seats, string Format, bool Started, string HostId, string[] Players);
    public record SeatChange(int Seats, int Number, string Occupant);

    [HttpPost("games/{id:guid}/room")]
    public async Task<IActionResult> Room(Guid id, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(Player)) return Unauthorized();
        // Opening or refreshing the host view renews its lease. A closed tab stops renewing.
        await db.Database.ExecuteSqlAsync($"""
            UPDATE sagestack.games SET host_expires_at = now() + interval '2 minutes'
            WHERE id = {id} AND host = {Player} AND (host_expires_at IS NULL OR host_expires_at > now())
              AND (host_expires_at IS NULL OR host_expires_at < now() + interval '90 seconds')
            """, ct);
        var room = await db.Database.SqlQuery<RoomRow>($"""
            SELECT name AS "Name", seats AS "Seats", format AS "Format", started AS "Started",
                   host AS "HostId", players AS "Players"
            FROM sagestack.games WHERE id = {id} AND {Player} = ANY(players)
              AND (host_expires_at IS NULL OR host_expires_at > now())
            """).SingleOrDefaultAsync(ct);
        if (room is null) return NotFound();
        var names = await db.Users.Where(u => room.Players.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Username, ct);
        return Ok(new { room.Name, room.Seats, room.Format, room.Started, Host = room.HostId == Player,
            Players = room.Players.Select(p => new { Id = p, Name = names.GetValueOrDefault(p) ?? "Player" }) });
    }

    [HttpPost("games/{id:guid}/seats")]
    public async Task<IActionResult> ChangeSeat(Guid id, SeatChange change, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(Player)) return Unauthorized();
        if (change.Number < 2 || change.Seats < 1 || (long)change.Number > (long)change.Seats + 1) return BadRequest();
        var adding = change.Number > change.Seats;
        var delta = adding ? 1 : -1;
        var changed = await db.Database.ExecuteSqlAsync($"""
            UPDATE sagestack.games SET seats = seats + {delta},
                players = CASE WHEN {change.Occupant}::text IS NULL THEN players ELSE array_remove(players, {change.Occupant}::text) END
            WHERE id = {id} AND host = {Player} AND NOT started AND seats = {change.Seats}
              AND (host_expires_at IS NULL OR host_expires_at > now())
              AND players[{change.Number}] IS NOT DISTINCT FROM {change.Occupant}::text
            """, ct);
        return changed == 1 ? NoContent() : Conflict();
    }

    [HttpPost("games/{id:guid}/leave")]
    public async Task<IActionResult> Leave(Guid id, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(Player)) return Unauthorized();
        await db.Database.ExecuteSqlAsync($"""
            WITH closed AS (DELETE FROM sagestack.games WHERE id = {id} AND host = {Player})
            UPDATE sagestack.games SET players = array_remove(players, {Player})
            WHERE id = {id} AND host <> {Player} AND {Player} = ANY(players)
            """, ct);
        return NoContent();
    }

    [HttpGet("decks")]
    public async Task<IActionResult> Decks(CancellationToken ct)
    {
        if (string.IsNullOrEmpty(Player)) return Unauthorized();
        return Ok(await db.Database.SqlQuery<DeckRow>($"""
            SELECT id AS "Id", name AS "Name", cards AS "Cards", revision AS "Revision"
            FROM sagestack.decks WHERE owner = {Player} ORDER BY lower(name), id
            """).ToListAsync(ct));
    }

    [HttpPut("decks/{id:guid}")]
    public async Task<IActionResult> Save(Guid id, DeckInput deck, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(Player)) return Unauthorized();
        if (id == Guid.Empty || string.IsNullOrWhiteSpace(deck.Name) || deck.Name.Length > 100 ||
            deck.Cards is null || deck.Cards.Length > 50000 || deck.Revision < 0) return BadRequest();

        var changed = deck.Revision == 0
            ? await db.Database.ExecuteSqlAsync($"""
                INSERT INTO sagestack.decks (id, owner, name, cards) VALUES ({id}, {Player}, {deck.Name.Trim()}, {deck.Cards})
                ON CONFLICT (id) DO NOTHING
                """, ct)
            : await db.Database.ExecuteSqlAsync($"""
                UPDATE sagestack.decks SET name = {deck.Name.Trim()}, cards = {deck.Cards}, revision = revision + 1
                WHERE id = {id} AND owner = {Player} AND revision = {deck.Revision}
                """, ct);
        return changed == 1 ? NoContent() : Conflict();
    }

    [HttpDelete("decks/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, [FromQuery] int revision, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(Player)) return Unauthorized();
        var changed = await db.Database.ExecuteSqlAsync($"""
            DELETE FROM sagestack.decks WHERE id = {id} AND owner = {Player} AND revision = {revision}
            """, ct);
        return changed == 1 ? NoContent() : Conflict();
    }
}
