using FamilyOrganizer.Application.Shopping;
using FamilyOrganizer.Domain.Shopping;
using Microsoft.AspNetCore.Mvc;

namespace FamilyOrganizer.Api.Controllers;

public record ToggleRequest(bool? Purchased);

[ApiController]
[Route("api/shopping")]
public class ShoppingController(ShoppingService shopping) : ControllerBase
{
    // ---- Categories
    [HttpGet("categories")]
    public Task<IReadOnlyList<ShoppingCategoryDto>> Categories(CancellationToken ct) => shopping.CategoriesAsync(ct);

    [HttpPost("categories")]
    public Task<ShoppingCategoryDto> CreateCategory(SaveCategoryRequest request, CancellationToken ct) => shopping.CreateCategoryAsync(request, ct);

    [HttpPut("categories/{id:guid}")]
    public Task<ShoppingCategoryDto> UpdateCategory(Guid id, SaveCategoryRequest request, CancellationToken ct) =>
        shopping.UpdateCategoryAsync(id, request, ct);

    [HttpPut("categories/order")]
    public async Task<IActionResult> ReorderCategories(ReorderCategoriesRequest request, CancellationToken ct)
    {
        await shopping.ReorderCategoriesAsync(request.Ids ?? [], ct);
        return NoContent();
    }

    [HttpDelete("categories/{id:guid}")]
    public async Task<IActionResult> DeleteCategory(Guid id, CancellationToken ct)
    {
        await shopping.DeleteCategoryAsync(id, ct);
        return NoContent();
    }

    // ---- Items
    [HttpGet("items")]
    public Task<IReadOnlyList<ShoppingItemDto>> Items(CancellationToken ct) => shopping.ListAsync(ct);

    [HttpPost("items")]
    public Task<ShoppingItemDto> Add(SaveItemRequest request, CancellationToken ct) => shopping.AddAsync(request, ShoppingItemSource.Manual, ct);

    [HttpPost("items/bulk")]
    public Task<IReadOnlyList<ShoppingItemDto>> AddMany(BulkAddRequest request, CancellationToken ct) => shopping.AddManyAsync(request, ct);

    [HttpPut("items/{id:guid}")]
    public Task<ShoppingItemDto> Update(Guid id, SaveItemRequest request, CancellationToken ct) => shopping.UpdateAsync(id, request, ct);

    [HttpPost("items/{id:guid}/toggle")]
    public Task<ShoppingItemDto> Toggle(Guid id, [FromBody] ToggleRequest? request, CancellationToken ct) =>
        shopping.TogglePurchasedAsync(id, request?.Purchased, ct);

    [HttpDelete("items/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await shopping.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpDelete("items/purchased")]
    public async Task<object> ClearPurchased(CancellationToken ct) => new { removed = await shopping.ClearPurchasedAsync(ct) };

    // ---- Generate from meals
    [HttpPost("generate")]
    public Task<IReadOnlyList<GeneratedItemDto>> Generate(GenerateRequest request, CancellationToken ct) =>
        shopping.GenerateAsync(request.From, request.To, ct);

    // ---- Suggestions & history
    [HttpGet("suggestions")]
    public Task<IReadOnlyList<SuggestionDto>> Suggestions(CancellationToken ct) => shopping.SuggestionsAsync(ct);

    [HttpPost("suggestions/{historyId:guid}/add")]
    public Task<ShoppingItemDto> AddSuggestion(Guid historyId, CancellationToken ct) => shopping.AddSuggestionAsync(historyId, ct);

    [HttpPost("suggestions/{historyId:guid}/dismiss")]
    public async Task<IActionResult> DismissSuggestion(Guid historyId, CancellationToken ct)
    {
        await shopping.DismissSuggestionAsync(historyId, ct);
        return NoContent();
    }

    [HttpGet("history")]
    public Task<IReadOnlyList<ItemHistoryDto>> History(CancellationToken ct) => shopping.HistoryAsync(ct);

    [HttpPut("history/{id:guid}")]
    public Task<ItemHistoryDto> UpdateHistory(Guid id, UpdateHistoryRequest request, CancellationToken ct) =>
        shopping.UpdateHistoryAsync(id, request, ct);

    [HttpGet("summary")]
    public Task<ShoppingSummaryDto> Summary(CancellationToken ct) => shopping.SummaryAsync(ct);
}
