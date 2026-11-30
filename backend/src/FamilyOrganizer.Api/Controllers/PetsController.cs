using FamilyOrganizer.Application.Pets;
using Microsoft.AspNetCore.Mvc;

namespace FamilyOrganizer.Api.Controllers;

[ApiController]
[Route("api/pets")]
public class PetsController(PetService pets, PetHabitatService habitats) : ControllerBase
{
    [HttpGet]
    public Task<PetsDto> List(CancellationToken ct) => pets.ListAsync(ct);

    [HttpPost]
    public Task<PetDto> Adopt(AdoptPetRequest request, CancellationToken ct) => pets.AdoptAsync(request, ct);

    [HttpPut("{id:guid}")]
    public Task<PetDto> Rename(Guid id, RenamePetRequest request, CancellationToken ct) => pets.RenameAsync(id, request, ct);

    [HttpPost("{id:guid}/move")]
    public Task<PetDto> Move(Guid id, MovePetRequest request, CancellationToken ct) => pets.MoveAsync(id, request, ct);

    [HttpPost("{id:guid}/feed")]
    public Task<PetCareResultDto> Feed(Guid id, FeedPetRequest? request, CancellationToken ct) => pets.FeedAsync(id, request, ct);

    [HttpPost("{id:guid}/water")]
    public Task<PetCareResultDto> Water(Guid id, CancellationToken ct) => pets.WaterAsync(id, ct);

    [HttpPost("{id:guid}/play")]
    public Task<PetCareResultDto> Play(Guid id, CancellationToken ct) => pets.PlayAsync(id, ct);

    [HttpPost("{id:guid}/call-back")]
    public Task<PetDto> CallBack(Guid id, CancellationToken ct) => pets.CallBackAsync(id, ct);

    [HttpPost("{id:guid}/release")]
    public async Task<IActionResult> Release(Guid id, ReleasePetRequest request, CancellationToken ct)
    {
        await pets.ReleaseAsync(id, request, ct);
        return NoContent();
    }

    [HttpPost("poops/{poopId:guid}/scoop")]
    public Task<PetCareResultDto> Scoop(Guid poopId, CancellationToken ct) => pets.ScoopAsync(poopId, ct);

    // ---- Habitats ----

    [HttpGet("habitats")]
    public Task<MemberHabitatsDto> Habitats([FromQuery] Guid? ownerId, CancellationToken ct) => habitats.GetAsync(ownerId, ct);

    [HttpPost("habitats")]
    public Task<MemberHabitatsDto> CreateHabitat(CreateHabitatRequest request, CancellationToken ct) => habitats.CreateAsync(request, ct);

    [HttpPut("habitats/{id:guid}")]
    public Task<MemberHabitatsDto> UpdateHabitat(Guid id, UpdateHabitatRequest request, CancellationToken ct) => habitats.UpdateAsync(id, request, ct);

    [HttpPost("habitats/{id:guid}/expand")]
    public Task<MemberHabitatsDto> Expand(Guid id, CancellationToken ct) => habitats.ExpandAsync(id, ct);

    [HttpPut("habitats/{id:guid}/layout")]
    public Task<MemberHabitatsDto> SaveLayout(Guid id, IReadOnlyList<LayoutItem> layout, CancellationToken ct) => habitats.SaveLayoutAsync(id, layout, ct);

    [HttpPost("habitats/{id:guid}/feed-all")]
    public Task<CareAllResultDto> FeedAll(Guid id, FeedPetRequest? request, CancellationToken ct) => pets.FeedAllAsync(id, request, ct);

    [HttpPost("habitats/{id:guid}/water-all")]
    public Task<CareAllResultDto> WaterAll(Guid id, CancellationToken ct) => pets.WaterAllAsync(id, ct);

    [HttpPost("decorations")]
    public Task<MemberHabitatsDto> BuyDecoration(BuyDecorationRequest request, CancellationToken ct) => habitats.BuyDecorationAsync(request, ct);
}
