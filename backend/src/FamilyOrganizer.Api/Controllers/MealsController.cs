using FamilyOrganizer.Application.Meals;
using Microsoft.AspNetCore.Mvc;

namespace FamilyOrganizer.Api.Controllers;

[ApiController]
[Route("api/meals")]
public class MealsController(MealService meals) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<MealDto>> List([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) =>
        meals.ListAsync(from, to, ct);

    [HttpGet("{id:guid}")]
    public Task<MealDto> Get(Guid id, CancellationToken ct) => meals.GetAsync(id, ct);

    [HttpPost]
    public Task<MealDto> Create(SaveMealRequest request, CancellationToken ct) => meals.CreateAsync(request, ct);

    [HttpPut("{id:guid}")]
    public Task<MealDto> Update(Guid id, SaveMealRequest request, CancellationToken ct) => meals.UpdateAsync(id, request, ct);

    [HttpPost("{id:guid}/copy")]
    public Task<MealDto> Copy(Guid id, CopyMealRequest request, CancellationToken ct) => meals.CopyAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await meals.DeleteAsync(id, ct);
        return NoContent();
    }
}
