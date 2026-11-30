using FamilyOrganizer.Application.Pets;
using Microsoft.AspNetCore.Mvc;

namespace FamilyOrganizer.Api.Controllers;

[ApiController]
[Route("api/pets")]
public class PetsController(PetService pets) : ControllerBase
{
    [HttpGet]
    public Task<PetsDto> List(CancellationToken ct) => pets.ListAsync(ct);

    [HttpPost]
    public Task<PetDto> Adopt(AdoptPetRequest request, CancellationToken ct) => pets.AdoptAsync(request, ct);

    [HttpPost("{id:guid}/feed")]
    public Task<PetCareResultDto> Feed(Guid id, FeedPetRequest? request, CancellationToken ct) => pets.FeedAsync(id, request, ct);

    [HttpPost("{id:guid}/water")]
    public Task<PetCareResultDto> Water(Guid id, CancellationToken ct) => pets.WaterAsync(id, ct);

    [HttpPost("{id:guid}/play")]
    public Task<PetCareResultDto> Play(Guid id, CancellationToken ct) => pets.PlayAsync(id, ct);

    [HttpPost("{id:guid}/poops/{index:int}/scoop")]
    public Task<PetCareResultDto> Scoop(Guid id, int index, CancellationToken ct) => pets.ScoopAsync(id, index, ct);
}
