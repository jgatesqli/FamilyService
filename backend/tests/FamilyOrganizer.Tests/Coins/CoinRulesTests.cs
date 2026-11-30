using FamilyOrganizer.Application.Coins;
using FamilyOrganizer.Application.Common;

namespace FamilyOrganizer.Tests.Coins;

public class CoinRulesTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(CoinService.MaxChoreReward)]
    public void Chore_rewards_from_zero_to_the_max_are_allowed(int coins) =>
        Assert.Equal(coins, CoinService.ValidateReward(coins));

    [Theory]
    [InlineData(-1)]
    [InlineData(CoinService.MaxChoreReward + 1)]
    public void Negative_or_huge_chore_rewards_are_rejected(int coins) =>
        Assert.Throws<ValidationException>(() => CoinService.ValidateReward(coins));
}
