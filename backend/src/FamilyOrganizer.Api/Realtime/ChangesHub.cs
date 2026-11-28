using FamilyOrganizer.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace FamilyOrganizer.Api.Realtime;

/// <summary>
/// Clients listen for "changed" messages carrying a list of topics (see <see cref="ChangeTopics"/>) and reload
/// the affected data. Keeps the kitchen screen and phones in sync.
/// </summary>
[Authorize]
public class ChangesHub : Hub;

public class SignalRChangeNotifier(IHubContext<ChangesHub> hub) : IChangeNotifier
{
    public Task NotifyAsync(params string[] topics) => hub.Clients.All.SendAsync("changed", topics);
}
