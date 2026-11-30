using FamilyOrganizer.Application.Coins;
using Microsoft.AspNetCore.Mvc;

namespace FamilyOrganizer.Api.Controllers;

[ApiController]
[Route("api/coins")]
public class CoinsController(CoinService coins) : ControllerBase
{
    /// <summary>Every active member's balance.</summary>
    [HttpGet]
    public Task<IReadOnlyList<CoinBalanceDto>> Balances(CancellationToken ct) => coins.ListBalancesAsync(ct);

    [HttpGet("{userId:guid}")]
    public Task<CoinHistoryDto> History(Guid userId, CancellationToken ct) => coins.GetHistoryAsync(userId, ct);

    /// <summary>Admins only: add (positive amount) or remove (negative amount) coins.</summary>
    [HttpPost("{userId:guid}/adjust")]
    public Task<CoinBalanceDto> Adjust(Guid userId, AdjustCoinsRequest request, CancellationToken ct) => coins.AdjustAsync(userId, request, ct);
}
