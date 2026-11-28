using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Recipes;
using Microsoft.AspNetCore.Mvc;

namespace FamilyOrganizer.Api.Controllers;

[ApiController]
[Route("api/recipes")]
public class RecipesController(RecipeService recipes) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<RecipeSummaryDto>> List(
        [FromQuery] string? search,
        [FromQuery] string? category,
        [FromQuery] bool favorites = false,
        CancellationToken ct = default) =>
        recipes.ListAsync(search, category, favorites, ct);

    [HttpGet("categories")]
    public Task<IReadOnlyList<string>> Categories(CancellationToken ct) => recipes.CategoriesAsync(ct);

    [HttpGet("{id:guid}")]
    public Task<RecipeDto> Get(Guid id, CancellationToken ct) => recipes.GetAsync(id, ct);

    [HttpPost]
    public Task<RecipeDto> Create(SaveRecipeRequest request, CancellationToken ct) => recipes.CreateAsync(request, ct);

    [HttpPut("{id:guid}")]
    public Task<RecipeDto> Update(Guid id, SaveRecipeRequest request, CancellationToken ct) => recipes.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await recipes.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/duplicate")]
    public Task<RecipeDto> Duplicate(Guid id, CancellationToken ct) => recipes.DuplicateAsync(id, ct);

    [HttpPut("{id:guid}/favorite")]
    public async Task<IActionResult> Favorite(Guid id, FavoriteRequest request, CancellationToken ct)
    {
        await recipes.SetFavoriteAsync(id, request.IsFavorite, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/photo")]
    [RequestSizeLimit(RecipeService.MaxPhotoBytes + 1024 * 1024)]
    public async Task<RecipeDto> UploadPhoto(Guid id, IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) throw new ValidationException("Choose a photo to upload.");
        await using var stream = file.OpenReadStream();
        return await recipes.SetPhotoAsync(id, stream, file.FileName, file.Length, ct);
    }

    [HttpDelete("{id:guid}/photo")]
    public async Task<IActionResult> DeletePhoto(Guid id, CancellationToken ct)
    {
        await recipes.DeletePhotoAsync(id, ct);
        return NoContent();
    }

    /// <summary>The URL carries a version (?v=), so the photo can be cached for a long time.</summary>
    [HttpGet("{id:guid}/photo")]
    public async Task<IActionResult> Photo(Guid id, CancellationToken ct)
    {
        var path = await recipes.GetPhotoPathAsync(id, ct);
        Response.Headers.CacheControl = "private, max-age=31536000, immutable";
        return PhysicalFile(path, "image/jpeg");
    }
}
