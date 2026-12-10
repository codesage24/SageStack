using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace SageNet.Api.Controllers;

[Authorize]
[Route("api/sagestack")]
public sealed class SageStackController(DataContext db) : BaseController
{
    private string Player => User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
    public record GameInput(Guid Id, string Name, int Seats);
    public record GameRow(Guid Id, string Name, int Seats, int Occupied, bool Joined, bool Host, bool Started);
    public record DeckInput(string Name, string Cards, int Revision);
    public record DeckRow(Guid Id, string Name, string Cards, int Revision);

    [HttpGet("games")]
    public async Task<IActionResult> Games(CancellationToken ct)
    {
        if (string.IsNullOrEmpty(Player)) return Unauthorized();
        return Ok(await db.Database.SqlQuery<GameRow>($"""
            SELECT id AS "Id", name AS "Name", seats AS "Seats", cardinality(players) AS "Occupied",
                {Player} = ANY(players) AS "Joined", host = {Player} AS "Host", started AS "Started"
            FROM sagestack.games
            WHERE {Player} = ANY(players) OR (NOT started AND cardinality(players) < seats)
            ORDER BY created_at DESC
            """).ToListAsync(ct));
    }

    [HttpPost("games")]
    public async Task<IActionResult> Create(GameInput game, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(Player)) return Unauthorized();
        if (game.Id == Guid.Empty || string.IsNullOrWhiteSpace(game.Name) || game.Name.Length > 100 || game.Seats < 2)
            return BadRequest();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO sagestack.games (id, name, seats, host, players)
            VALUES ({game.Id}, {game.Name.Trim()}, {game.Seats}, {Player}, ARRAY[{Player}]::text[])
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
            WHERE id = {id} AND NOT started AND cardinality(players) < seats AND NOT ({Player} = ANY(players))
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
